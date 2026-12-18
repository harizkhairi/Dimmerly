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
"%framework%\csc.exe" /nologo /codepage:65001 /optimize+ /target:winexe ^
  /lib:"%framework%\WPF" ^
  /reference:System.Management.dll,System.Xaml.dll,WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Drawing.dll,System.Windows.Forms.dll ^
  /resource:Dimmerly.xaml,layout /win32icon:Dimmerly.ico ^
  /out:bin\Dimmerly.exe Dimmerly.cs
set "result=%errorlevel%"
if "%result%"=="0" echo Built bin\Dimmerly.exe
popd
exit /b %result%
