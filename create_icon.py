#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
智慧AI平台专业图标生成器
生成一个现代、专业的AI脑部图标，带渐变效果
"""

from PIL import Image, ImageDraw, ImageFont
import math

def create_ai_icon():
    """创建专业的AI平台图标"""
    
    # 创建多个尺寸的图标（ICO格式支持）
    sizes = [256, 128, 64, 48, 32, 16]
    images = []
    
    for size in sizes:
        # 创建RGBA图像（支持透明背景）
        img = Image.new('RGBA', (size, size), (0, 0, 0, 0))
        draw = ImageDraw.Draw(img)
        
        # 计算缩放比例
        scale = size / 256.0
        
        # 定义渐变蓝色
        gradient_start = (33, 150, 243)   # 亮蓝色
        gradient_end = (13, 71, 161)      # 深蓝色
        
        # 绘制主圆形背景（带渐变效果）
        center = size // 2
        radius = int(size * 0.42)
        
        # 绘制渐变圆形
        for r in range(radius, 0, -1):
            # 计算渐变颜色
            ratio = (radius - r) / radius
            color = tuple(int(gradient_start[i] + (gradient_end[i] - gradient_start[i]) * ratio) for i in range(3))
            draw.ellipse(
                [(center - r, center - r), (center + r, center + r)],
                fill=color + (255,)
            )
        
        # 绘制AI脑部图案（简化的神经网络节点）
        node_radius = max(2, int(size * 0.035))
        line_width = max(1, int(size * 0.012))
        
        # 定义神经网络节点位置（相对于中心）
        nodes = [
            # 第一层（左侧）
            (-0.25, -0.2),
            (-0.25, 0),
            (-0.25, 0.2),
            # 第二层（中间）
            (0, -0.25),
            (0, -0.08),
            (0, 0.08),
            (0, 0.25),
            # 第三层（右侧）
            (0.25, -0.2),
            (0.25, 0),
            (0.25, 0.2),
        ]
        
        # 转换为实际坐标
        node_coords = [(int(center + x * size), int(center + y * size)) for x, y in nodes]
        
        # 绘制连接线（神经网络连接）
        connections = [
            # 第一层到第二层
            (0, 3), (0, 4), (0, 5),
            (1, 4), (1, 5), (1, 6),
            (2, 5), (2, 6),
            # 第二层到第三层
            (3, 7), (3, 8),
            (4, 7), (4, 8), (4, 9),
            (5, 8), (5, 9),
            (6, 9),
        ]
        
        for start, end in connections:
            draw.line(
                [node_coords[start], node_coords[end]],
                fill=(255, 255, 255, 200),
                width=line_width
            )
        
        # 绘制节点
        for x, y in node_coords:
            # 外圈（白色光晕）
            glow_radius = node_radius + max(1, int(size * 0.01))
            draw.ellipse(
                [(x - glow_radius, y - glow_radius), (x + glow_radius, y + glow_radius)],
                fill=(255, 255, 255, 150)
            )
            # 内圈（实心白色）
            draw.ellipse(
                [(x - node_radius, y - node_radius), (x + node_radius, y + node_radius)],
                fill=(255, 255, 255, 255)
            )
        
        # 添加外圈边框（可选，增加层次感）
        border_width = max(1, int(size * 0.015))
        border_radius = int(size * 0.45)
        draw.ellipse(
            [(center - border_radius, center - border_radius), 
             (center + border_radius, center + border_radius)],
            outline=(255, 255, 255, 100),
            width=border_width
        )
        
        images.append(img)
    
    # 保存为ICO文件（包含多种尺寸）
    images[0].save(
        'app_icon.ico',
        format='ICO',
        sizes=[(img.width, img.height) for img in images],
        append_images=images[1:]
    )
    
    print("[OK] Icon generated: app_icon.ico")
    print("     Sizes: 256x256, 128x128, 64x64, 48x48, 32x32, 16x16")
    
    # 同时保存一个预览PNG（最大尺寸）
    images[0].save('app_icon_preview.png', format='PNG')
    print("[OK] Preview generated: app_icon_preview.png")


if __name__ == '__main__':
    try:
        create_ai_icon()
        print("\n[SUCCESS] Icon creation completed!")
        print("\nNext steps:")
        print("1. Copy app_icon.ico to project root")
        print("2. Update AiCallPlatform.csproj to add icon configuration")
        print("3. Rebuild the project")
    except Exception as e:
        print(f"[ERROR] Failed: {e}")
        print("\nPlease install Pillow:")
        print("pip install Pillow")

