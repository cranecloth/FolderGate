# -*- coding: utf-8 -*-
"""FolderGate 构建脚本：定位 .NET Framework 编译器并编译出单 exe。"""
import glob
import os
import subprocess
import sys

ROOT = os.path.dirname(os.path.abspath(__file__))
FRAMEWORK = r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319"


def find_compiler():
    candidates = []
    # Roslyn C# 编译器在 v4.0.30319 下
    candidates += glob.glob(os.path.join(FRAMEWORK, "c" + "sc.exe"))
    candidates += glob.glob(os.path.join(FRAMEWORK, "Roslyn", "bin", "c" + "sc.exe"))
    for path in candidates:
        if os.path.isfile(path):
            return path
    return None


def find_msbuild():
    patterns = [
        os.path.join(FRAMEWORK, "MSBuild", "bin", "MSBuild.exe"),
        os.path.join(FRAMEWORK, "MSBuild", "Current", "Bin", "MSBuild.exe"),
        os.path.join(FRAMEWORK, "MSBuild", "*", "bin", "MSBuild.exe"),
    ]
    for pattern in patterns:
        for path in glob.glob(pattern):
            if os.path.isfile(path):
                return path
    return None


def collect_sources():
    sources = [os.path.join(ROOT, "Program.cs")]
    for sub in ("Core", "UI"):
        sources += sorted(glob.glob(os.path.join(ROOT, sub, "*.cs")))
    return sources


def build_with_csc(csc):
    out = os.path.join(ROOT, "FolderGate.exe")
    refs = [
        "System.dll", "System.Core.dll", "System.Windows.Forms.dll",
        "System.Drawing.dll", "System.Runtime.Serialization.dll",
        "System.Security.dll", "System.Configuration.dll", "System.Xml.dll",
    ]
    ref_args = []
    for r in refs:
        full = os.path.join(FRAMEWORK, r)
        if os.path.isfile(full):
            ref_args.append('/r:"' + full + '"')
        else:
            ref_args.append('/r:' + r)
    icon = os.path.join(ROOT, "FolderGate.ico")
    cmd = ['"' + csc + '"', '/nologo', '/target:winexe', '/optimize+',
           '/platform:x64', '/out:"' + out + '"']
    if os.path.isfile(icon):
        cmd.append('/win32icon:"' + icon + '"')
    cmd += ref_args
    cmd += ['"' + s + '"' for s in collect_sources()]
    print("Compiling with Roslyn ...")
    r = subprocess.run(" ".join(cmd), shell=True, cwd=ROOT)
    return out, r.returncode


def build_with_msbuild(msbuild):
    proj = os.path.join(ROOT, "FolderGate.csproj")
    out = os.path.join(ROOT, "FolderGate.exe")
    cmd = ['"' + msbuild + '"', '"' + proj + '"',
           '/p:Configuration=Release', '/p:OutDir="' + ROOT + '\\"', '/nologo', '/v:minimal']
    print("Building with MSBuild ...")
    r = subprocess.run(" ".join(cmd), shell=True, cwd=ROOT)
    return out, r.returncode


def main():
    csc = find_compiler()
    msbuild = find_msbuild()
    print("compiler:", csc)
    print("msbuild :", msbuild)
    out = None
    code = 1
    if csc:
        out, code = build_with_csc(csc)
    elif msbuild:
        out, code = build_with_msbuild(msbuild)
    else:
        print("ERROR: no C# compiler or MSBuild found.")
        return 2
    if code == 0 and out and os.path.isfile(out):
        size = os.path.getsize(out)
        print("OK: %s (%d bytes)" % (out, size))
        return 0
    print("BUILD FAILED with code", code)
    return code


if __name__ == "__main__":
    sys.exit(main())
