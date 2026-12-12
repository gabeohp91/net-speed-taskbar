@echo off
rem Bien dich TocDoMang.exe bang csc.exe co san trong Windows (.NET Framework 4.x), khong can cai gi.
rem Tham so 1 (tuy chon): duong dan xuat, mac dinh TocDoMang.exe canh ma nguon.
cd /d "%~dp0"
set "OUT=%~1"
if not defined OUT set "OUT=TocDoMang.exe"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /optimize+ /win32manifest:app.manifest /win32icon:TocDoMang.ico /resource:TocDoMang.ico,TocDoMang.ico /out:"%OUT%" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll TocDoMang.cs || exit /b 1
echo OK
