# -*- coding: utf-8 -*-
"""编译并运行 ACL 核心自测。"""
import glob
import os
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SELF = os.path.join(ROOT, "selftest")
FRAMEWORK = r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
CSC = os.path.join(FRAMEWORK, "c" + "sc.exe")

refs = ["System.dll", "System.Core.dll", "System.Security.dll", "System.Runtime.Serialization.dll", "System.Xml.dll"]
ref_args = ['/r:"' + os.path.join(FRAMEWORK, r) + '"' for r in refs]
sources = sorted(glob.glob(os.path.join(ROOT, "Core", "*.cs"))) + [os.path.join(SELF, "SelfTest.cs")]
# 排除依赖 WinForms 的模块
sources = [s for s in sources if not s.endswith("AutoLockMonitor.cs") and not s.endswith("ShellIntegration.cs")]
out = os.path.join(SELF, "SelfTest.exe")

cmd = ['"' + CSC + '"', '/nologo', '/target:exe', '/out:"' + out + '"'] + ref_args + ['"' + s + '"' for s in sources]
r = subprocess.run(" ".join(cmd), shell=True, cwd=ROOT)
if r.returncode != 0:
    print("COMPILE FAILED", r.returncode)
    sys.exit(r.returncode)

print("--- Running self test ---")
r = subprocess.run('"' + out + '"', shell=True, cwd=ROOT)
sys.exit(r.returncode)
