# -*- coding: utf-8 -*-
"""用 Windows GDI 截取全屏并保存为 BMP（无需 PIL / 第三方库）。"""
import ctypes
import struct
import sys
from ctypes import wintypes

user32 = ctypes.windll.user32
gdi32 = ctypes.windll.gdi32

class BITMAPINFOHEADER(ctypes.Structure):
    _fields_ = [
        ("biSize", wintypes.DWORD),
        ("biWidth", wintypes.LONG),
        ("biHeight", wintypes.LONG),
        ("biPlanes", wintypes.WORD),
        ("biBitCount", wintypes.WORD),
        ("biCompression", wintypes.DWORD),
        ("biSizeImage", wintypes.DWORD),
        ("biXPelsPerMeter", wintypes.LONG),
        ("biYPelsPerMeter", wintypes.LONG),
        ("biClrUsed", wintypes.DWORD),
        ("biClrImportant", wintypes.DWORD),
    ]

def capture(path):
    width = user32.GetSystemMetrics(0)
    height = user32.GetSystemMetrics(1)
    hdc = user32.GetDC(0)
    memdc = gdi32.CreateCompatibleDC(hdc)
    bmp = gdi32.CreateCompatibleBitmap(hdc, width, height)
    gdi32.SelectObject(memdc, bmp)
    gdi32.BitBlt(memdc, 0, 0, width, height, hdc, 0, 0, 0x00CC0020)  # SRCCOPY

    bi = BITMAPINFOHEADER()
    bi.biSize = ctypes.sizeof(BITMAPINFOHEADER)
    bi.biWidth = width
    bi.biHeight = height
    bi.biPlanes = 1
    bi.biBitCount = 32
    bi.biCompression = 0
    stride = ((width * 32 + 31) // 32) * 4
    image_size = stride * height
    buffer = ctypes.create_string_buffer(image_size)
    gdi32.GetDIBits(memdc, bmp, 0, height, buffer, ctypes.byref(bi), 0)

    header = struct.pack("<2sIHHI", b"BM", 54 + image_size, 0, 0, 54)
    info = struct.pack("<IiiHHIIiiII", ctypes.sizeof(BITMAPINFOHEADER), width, height,
                       1, 32, 0, image_size, 0, 0, 0, 0)
    with open(path, "wb") as f:
        f.write(header)
        f.write(info)
        f.write(buffer.raw)

    gdi32.DeleteObject(bmp)
    gdi32.DeleteDC(memdc)
    user32.ReleaseDC(0, hdc)
    print("saved %s (%dx%d)" % (path, width, height))

if __name__ == "__main__":
    capture(sys.argv[1] if len(sys.argv) > 1 else "screenshot.bmp")
