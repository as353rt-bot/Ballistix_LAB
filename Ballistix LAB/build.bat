@echo off
setlocal
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe

if not exist "%CSC%" (
    echo ERROR: C# compiler not found at %CSC%
    exit /b 1
)

echo [1/2] Compiling Ballistix LAB.exe...
"%CSC%" /nologo /unsafe /optimize+ /codepage:65001 /platform:x64 /target:winexe /win32icon:"%~dp0ballistix.ico" /out:"%~dp0Ballistix LAB.exe" ^
  /reference:System.dll ^
  /reference:System.Core.dll ^
  /reference:System.Drawing.dll ^
  /reference:System.Windows.Forms.dll ^
  /reference:System.Xaml.dll ^
  /reference:"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF\WindowsBase.dll" ^
  /reference:"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF\PresentationCore.dll" ^
  /reference:"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF\PresentationFramework.dll" ^
  /reference:"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF\WindowsFormsIntegration.dll" ^
  "%~dp0src\Program.cs" ^
  "%~dp0src\Physics\Loc.cs" ^
  "%~dp0src\Physics\MaterialDef.cs" ^
  "%~dp0src\Physics\ShellDef.cs" ^
  "%~dp0src\Physics\PhysicsCatalogValidator.cs" ^
  "%~dp0src\Physics\BallisticReference.cs" ^
  "%~dp0src\Physics\ParticleWorld.cs" ^
  "%~dp0src\Physics\SceneAssembler.cs" ^
  "%~dp0src\UI\AnimatedButton.cs" ^
  "%~dp0src\UI\TargetPickerDialog.cs" ^
  "%~dp0src\UI\SimRenderer.cs" ^
  "%~dp0src\UI\SimCanvas.cs" ^
  "%~dp0src\UI\PaintEditorControl.cs" ^
  "%~dp0src\UI\RenderModeControl.cs" ^
  "%~dp0src\UI\MainForm.cs"

if errorlevel 1 (
    echo BUILD FAILED for Ballistix LAB.exe
    exit /b 1
)

echo [2/2] Compiling ContinuumTests.exe...
"%CSC%" /nologo /unsafe /optimize+ /codepage:65001 /platform:x64 /target:exe /out:"%~dp0ContinuumTests.exe" ^
  /reference:System.dll ^
  /reference:System.Core.dll ^
  /reference:System.Drawing.dll ^
  "%~dp0tests\ContinuumTests.cs" ^
  "%~dp0src\Physics\Loc.cs" ^
  "%~dp0src\Physics\MaterialDef.cs" ^
  "%~dp0src\Physics\ShellDef.cs" ^
  "%~dp0src\Physics\PhysicsCatalogValidator.cs" ^
  "%~dp0src\Physics\BallisticReference.cs" ^
  "%~dp0src\Physics\ParticleWorld.cs" ^
  "%~dp0src\Physics\SceneAssembler.cs" ^
  "%~dp0src\UI\SimRenderer.cs"

if errorlevel 1 (
    echo BUILD FAILED for ContinuumTests.exe
    exit /b 1
)

echo Build succeeded: Ballistix LAB.exe and ContinuumTests.exe
exit /b 0
