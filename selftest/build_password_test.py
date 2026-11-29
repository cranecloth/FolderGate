# -*- coding: utf-8 -*-
"""编译并运行密码服务自测。"""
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
sources = [os.path.join(ROOT, "Core", "Models.cs"), os.path.join(ROOT, "Core", "ConfigStore.cs"),
           os.path.join(ROOT, "Core", "PasswordService.cs"), os.path.join(SELF, "PasswordTest.cs")]
out = os.path.join(SELF, "PasswordTest.exe")

cmd = ['"' + CSC + '"', '/nologo', '/target:exe', '/out:"' + out + '"'] + ref_args + ['"' + s + '"' for s in sources]
r = subprocess.run(" ".join(cmd), shell=True, cwd=ROOT)
if r.returncode != 0:
    print("COMPILE FAILED", r.returncode)
    sys.exit(r.returncode)
print("--- Running password test ---")
r = subprocess.run('"' + out + '"', shell=True, cwd=ROOT)
sys.exit(r.returncode)
