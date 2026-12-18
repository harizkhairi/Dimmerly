@echo off
setlocal
pushd "%~dp0" || exit /b 1
set "framework=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%framework%\csc.exe" set "framework=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319"
if not exist "%framework%\csc.exe" (
    echo The .NET Framework C# compiler is missing. Check that .NET Framework 4.8 is installed.
    popd
    exit /b 1
)
if not exist bin mkdir bin
"%framework%\csc.exe" /nologo /codepage:65001 /optimize+ /target:exe /main:Dimmerly.Check ^
  /lib:"%framework%\WPF" ^
  /reference:System.Management.dll,System.Xaml.dll,WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Drawing.dll,System.Windows.Forms.dll ^
  /resource:Dimmerly.xaml,layout /win32icon:Dimmerly.ico ^
  /out:bin\Checks.exe Dimmerly.cs Check.cs
if errorlevel 1 goto failed
bin\Checks.exe %*
:failed
set "result=%errorlevel%"
popd
exit /b %result%
