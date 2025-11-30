using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

namespace OMNINET.Services
{
    /// <summary>
    /// 本地图片服务器 - 提供图片的 HTTP 访问
    /// 解决大图片 base64 编码导致的性能问题
    /// </summary>
    public class LocalImageServer : IDisposable
    {
        private HttpListener _listener;
        private Thread _serverThread;
        private volatile bool _isRunning; // volatile 确保多线程可见性
        private volatile bool _isDisposed;
        private readonly string _basePath;
        private readonly int _port;
        private string _prefix; // 移除 readonly，允许动态切换端口时修改
        private readonly ManualResetEventSlim _stopEvent = new ManualResetEventSlim(false);

        /// <summary>
        /// 服务器地址（例如：http://localhost:8888/）
        /// </summary>
        public string ServerUrl { get; private set; }

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="basePath">图片存储的基础路径（AppData/Attachments）</param>
        /// <param name="port">监听端口（默认8888）</param>
        public LocalImageServer(string basePath, int port = 8888)
        {
            _basePath = basePath;
            _port = port;
            _prefix = $"http://localhost:{port}/";
            ServerUrl = _prefix;
        }

        /// <summary>
        /// 启动服务器
        /// </summary>
        public bool Start()
        {
            if (_isRunning)
            {
                System.Diagnostics.Debug.WriteLine("⚠️ 图片服务器已在运行");
                return true;
            }

            try
            {
                _listener = new HttpListener();
                _listener.Prefixes.Add(_prefix);
                _listener.Start();
                _isRunning = true;

                // 在后台线程中处理请求
                _serverThread = new Thread(HandleRequests)
                {
                    IsBackground = true,
                    Name = "LocalImageServer"
                };
                _serverThread.Start();

                System.Diagnostics.Debug.WriteLine($"✅ 图片服务器已启动: {ServerUrl}");
                return true;
            }
            catch (HttpListenerException ex)
            {
                // 端口被占用，尝试其他端口
                System.Diagnostics.Debug.WriteLine($"⚠️ 端口 {_port} 被占用: {ex.Message}");
                
                // 尝试其他端口
                for (int tryPort = _port + 1; tryPort < _port + 10; tryPort++)
                {
                    try
                    {
                        var tryPrefix = $"http://localhost:{tryPort}/";
                        _listener = new HttpListener();
                        _listener.Prefixes.Add(tryPrefix);
                        _listener.Start();
                        _isRunning = true;
                        
                        _prefix = tryPrefix;
                        ServerUrl = tryPrefix;

                        _serverThread = new Thread(HandleRequests)
                        {
                            IsBackground = true,
                            Name = "LocalImageServer"
                        };
                        _serverThread.Start();

                        System.Diagnostics.Debug.WriteLine($"✅ 图片服务器已启动（备用端口）: {ServerUrl}");
                        return true;
                    }
                    catch
                    {
                        continue;
                    }
                }
                
                System.Diagnostics.Debug.WriteLine($"❌ 无法启动图片服务器: 端口 {_port}-{_port + 9} 均被占用");
                return false;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 启动图片服务器失败: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// 停止服务器（线程安全，可重复调用）
        /// </summary>
        public void Stop()
        {
            if (!_isRunning) return;

            try
            {
                _isRunning = false;
                _stopEvent.Set(); // 通知后台线程停止
                
                // 优雅关闭 HttpListener
                try
                {
                    _listener?.Stop();
                }
                catch (ObjectDisposedException)
                {
                    // 已被释放，忽略
                }
                
                // 等待后台线程结束（最多等待 1 秒）
                if (_serverThread != null && _serverThread.IsAlive)
                {
                    if (!_serverThread.Join(TimeSpan.FromSeconds(1)))
                    {
                        System.Diagnostics.Debug.WriteLine("⚠️ 图片服务器线程未能在1秒内停止");
                    }
                }
                
                System.Diagnostics.Debug.WriteLine("✅ 图片服务器已停止");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ 停止图片服务器时出错: {ex.Message}");
            }
        }

        /// <summary>
        /// 处理 HTTP 请求
        /// </summary>
        private void HandleRequests()
        {
            while (_isRunning && !_stopEvent.IsSet)
            {
                try
                {
                    // 使用异步方式获取上下文，以便检查停止信号
                    var asyncResult = _listener.BeginGetContext(null, null);
                    
                    // 等待请求或停止信号（最多等待 500ms 后重新检查）
                    int waitResult = WaitHandle.WaitAny(new[]
                    {
                        asyncResult.AsyncWaitHandle,
                        _stopEvent.WaitHandle
                    }, TimeSpan.FromMilliseconds(500));
                    
                    if (_stopEvent.IsSet || !_isRunning)
                    {
                        // 收到停止信号，退出循环
                        break;
                    }
                    
                    if (waitResult == 0)
                    {
                        // 有新请求到来
                        try
                        {
                            var context = _listener.EndGetContext(asyncResult);
                            Task.Run(() => ProcessRequest(context));
                        }
                        catch (ObjectDisposedException)
                        {
                            // Listener 已被释放，退出循环
                            break;
                        }
                    }
                    // waitResult == WaitHandle.WaitTimeout 时继续循环检查
                }
                catch (HttpListenerException)
                {
                    // 服务器停止时会抛出异常，这是正常的
                    break;
                }
                catch (ObjectDisposedException)
                {
                    // Listener 已被释放，退出循环
                    break;
                }
                catch (Exception ex)
                {
                    if (_isRunning)
                    {
                        System.Diagnostics.Debug.WriteLine($"⚠️ 处理请求时出错: {ex.Message}");
                    }
                }
            }
            
            System.Diagnostics.Debug.WriteLine("✅ 图片服务器请求处理线程已退出");
        }

        /// <summary>
        /// 处理单个请求
        /// </summary>
        private void ProcessRequest(HttpListenerContext context)
        {
            var request = context.Request;
            var response = context.Response;

            try
            {
                // 解析请求路径（例如：/filename.png）
                var urlPath = request.Url.AbsolutePath.TrimStart('/');
                
                System.Diagnostics.Debug.WriteLine($"🌐 收到HTTP请求: {request.Url} -> {urlPath}");
                
                if (string.IsNullOrEmpty(urlPath))
                {
                    // 根路径，返回状态信息
                    SendTextResponse(response, "LocalImageServer is running", "text/plain");
                    System.Diagnostics.Debug.WriteLine($"✅ 返回服务器状态信息");
                    return;
                }

                // 安全检查：防止路径遍历攻击
                if (urlPath.Contains("..") || urlPath.Contains("\\") || Path.IsPathRooted(urlPath))
                {
                    System.Diagnostics.Debug.WriteLine($"⚠️ 拒绝不安全的路径: {urlPath}");
                    response.StatusCode = 403;
                    response.Close();
                    return;
                }

                // 构建完整文件路径
                var filePath = Path.Combine(_basePath, urlPath);
                System.Diagnostics.Debug.WriteLine($"📂 映射文件路径: {filePath}");

                if (!File.Exists(filePath))
                {
                    System.Diagnostics.Debug.WriteLine($"⚠️ 文件不存在: {filePath}");
                    response.StatusCode = 404;
                    SendTextResponse(response, "File not found", "text/plain");
                    return;
                }

                // 读取并发送文件
                SendFileResponse(response, filePath);
                System.Diagnostics.Debug.WriteLine($"📷 已发送图片: {urlPath}");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 处理请求失败: {ex.Message}");
                try
                {
                    response.StatusCode = 500;
                    response.Close();
                }
                catch { }
            }
        }

        /// <summary>
        /// 发送文件响应
        /// </summary>
        private void SendFileResponse(HttpListenerResponse response, string filePath)
        {
            var extension = Path.GetExtension(filePath).ToLower();
            var contentType = GetContentType(extension);

            response.ContentType = contentType;
            response.AddHeader("Cache-Control", "public, max-age=3600"); // 缓存1小时
            response.AddHeader("Access-Control-Allow-Origin", "*"); // 允许跨域

            using (var fileStream = File.OpenRead(filePath))
            {
                response.ContentLength64 = fileStream.Length;
                fileStream.CopyTo(response.OutputStream);
            }

            response.Close();
        }

        /// <summary>
        /// 发送文本响应
        /// </summary>
        private void SendTextResponse(HttpListenerResponse response, string text, string contentType)
        {
            response.ContentType = contentType;
            var buffer = System.Text.Encoding.UTF8.GetBytes(text);
            response.ContentLength64 = buffer.Length;
            response.OutputStream.Write(buffer, 0, buffer.Length);
            response.Close();
        }

        /// <summary>
        /// 根据文件扩展名获取 MIME 类型
        /// </summary>
        private string GetContentType(string extension)
        {
            switch (extension)
            {
                case ".png": return "image/png";
                case ".jpg":
                case ".jpeg": return "image/jpeg";
                case ".gif": return "image/gif";
                case ".bmp": return "image/bmp";
                case ".webp": return "image/webp";
                case ".svg": return "image/svg+xml";
                case ".ico": return "image/x-icon";
                default: return "application/octet-stream";
            }
        }

        /// <summary>
        /// 获取图片的 HTTP URL
        /// </summary>
        /// <param name="filePath">完整文件路径</param>
        /// <returns>HTTP URL</returns>
        public string GetImageUrl(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                return null;

            try
            {
                // 计算相对于基础路径的相对路径（兼容 .NET Framework 4.x）
                var baseUri = new Uri(_basePath.TrimEnd('\\') + "\\");
                var fileUri = new Uri(filePath);
                var relativePath = baseUri.MakeRelativeUri(fileUri).ToString();
                
                // URL 已经使用正斜杠，无需转换
                // 但需要进行 URL 解码（MakeRelativeUri 会进行编码）
                var urlPath = Uri.UnescapeDataString(relativePath);
                
                return $"{ServerUrl}{urlPath}";
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ 生成图片URL失败: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// 释放资源
        /// </summary>
        public void Dispose()
        {
            if (_isDisposed) return;
            _isDisposed = true;
            
            Stop();
            
            try
            {
                _listener?.Close();
            }
            catch (ObjectDisposedException)
            {
                // 已被释放，忽略
            }
            
            try
            {
                _stopEvent?.Dispose();
            }
            catch (ObjectDisposedException)
            {
                // 已被释放，忽略
            }
        }
    }
}

