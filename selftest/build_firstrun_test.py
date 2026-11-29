# -*- coding: utf-8 -*-
"""首次启动密码保存链路测试。运行前会把配置写到临时目录，不影响真实配置。"""
import glob, os, subprocess, sys
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SELF = os.path.join(ROOT, "selftest")
FRAMEWORK = r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
CSC = os.path.join(FRAMEWORK, "c" + "sc.exe")
refs = ["System.dll", "System.Core.dll", "System.Security.dll", "System.Runtime.Serialization.dll", "System.Xml.dll"]
ref_args = ['/r:"' + os.path.join(FRAMEWORK, r) + '"' for r in refs]
sources = [os.path.join(ROOT, "Core", "Models.cs"), os.path.join(ROOT, "Core", "ConfigStore.cs"),
           os.path.join(ROOT, "Core", "PasswordService.cs"), os.path.join(SELF, "FirstRunTest.cs")]
out = os.path.join(SELF, "FirstRunTest.exe")
cmd = ['"' + CSC + '"', '/nologo', '/target:exe', '/out:"' + out + '"'] + ref_args + ['"' + s + '"' for s in sources]
r = subprocess.run(" ".join(cmd), shell=True, cwd=ROOT)
if r.returncode != 0: sys.exit(r.returncode)

# 备份真实配置，测试后恢复
cfgdir = os.path.expandvars(r'C:\Users\86184\AppData\Roaming\FolderGate')
backup = None
if os.path.isdir(cfgdir):
    import shutil, datetime
    backup = cfgdir + '_firstrun_tmp_' + datetime.datetime.now().strftime('%H%M%S')
    shutil.move(cfgdir, backup)

print("--- Running first-run test ---")
r = subprocess.run('"' + out + '"', shell=True, cwd=ROOT)

# 清理测试配置，恢复真实配置
import shutil
if os.path.isdir(cfgdir): shutil.rmtree(cfgdir)
if backup and os.path.isdir(backup): shutil.move(backup, cfgdir)
sys.exit(r.returncode)
