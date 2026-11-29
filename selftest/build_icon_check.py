# -*- coding: utf-8 -*-
"""编译并运行图标资源提取自测。"""
import os
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SELF = os.path.join(ROOT, "selftest")
FRAMEWORK = r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
CSC = os.path.join(FRAMEWORK, "c" + "sc.exe")
refs = ["System.dll", "System.Drawing.dll"]
ref_args = ['/r:"' + os.path.join(FRAMEWORK, r) + '"' for r in refs]
out = os.path.join(SELF, "IconCheck.exe")

cmd = ['"' + CSC + '"', '/nologo', '/target:exe', '/out:"' + out + '"']
cmd += ref_args + ['"' + os.path.join(SELF, "IconCheck.cs") + '"']
r = subprocess.run(" ".join(cmd), shell=True, cwd=ROOT)
if r.returncode != 0:
    print("COMPILE FAILED", r.returncode)
    sys.exit(r.returncode)
print("--- Running icon check ---")
r = subprocess.run('"' + out + '"', shell=True, cwd=ROOT)
sys.exit(r.returncode)
