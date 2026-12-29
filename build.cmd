@echo off
setlocal
cd /d "%~dp0"
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
"%CSC%" /nologo /codepage:65001 /optimize+ /target:winexe /win32icon:shelf.ico /win32manifest:app.manifest /resource:catalog.tsv,catalog /resource:archive.tsv,archive /r:System.Net.Http.dll /r:System.IO.Compression.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:Microsoft.VisualBasic.dll /out:TrainerShelf.exe Catalog.cs Packages.cs Downloads.cs Shelf.cs DownloadWindow.cs
exit /b %errorlevel%
