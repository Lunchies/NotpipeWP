@echo off
rem ============================================================================
rem  NotPipeWP - one-click build.
rem
rem    build.bat            build NotPipeWP.xap
rem    build.bat deploy     build and install on the connected phone
rem    build.bat debug      Debug configuration instead of Release
rem
rem  Needs: Visual Studio 2013 or 2015 with the Windows Phone 8.1 SDK installed.
rem  Downloads nuget.exe and Newtonsoft.Json by itself (internet required once).
rem ============================================================================
rem --- double-click protection: reopen in a window that stays open ---
if /i "%~1"=="_k" goto :k_done
echo %cmdcmdline% | find /i "%~nx0" >nul
if errorlevel 1 goto :k_done
cmd /k ""%~f0" _k %*"
exit /b
:k_done
if /i "%~1"=="_k" shift /1
setlocal EnableExtensions
cd /d "%~dp0"

set "CONFIG=Release"
set "PLATFORM=AnyCPU"
set "DEPLOY="

:parse_args
if "%~1"=="" goto :args_done
if /i "%~1"=="deploy" set "DEPLOY=1"
if /i "%~1"=="debug" set "CONFIG=Debug"
shift
goto :parse_args
:args_done

set "PF86=%ProgramFiles%"
if defined ProgramFiles(x86) set "PF86=%ProgramFiles(x86)%"

echo.
echo [1/4] Looking for MSBuild...
set "MSBUILD="
if defined MSBUILD_PATH if exist "%MSBUILD_PATH%" set "MSBUILD=%MSBUILD_PATH%"
if not defined MSBUILD if exist "%PF86%\MSBuild\14.0\Bin\MSBuild.exe" set "MSBUILD=%PF86%\MSBuild\14.0\Bin\MSBuild.exe"
if not defined MSBUILD if exist "%PF86%\MSBuild\12.0\Bin\MSBuild.exe" set "MSBUILD=%PF86%\MSBuild\12.0\Bin\MSBuild.exe"
if not defined MSBUILD goto :no_msbuild
echo       %MSBUILD%
if not exist "%PF86%\MSBuild\Microsoft\WindowsPhone\v8.1" echo       WARNING: Windows Phone 8.1 SDK build files were not found, the build will probably fail.

echo.
echo [2/4] Preparing Newtonsoft.Json...
if exist "lib\Newtonsoft.Json.dll" goto :json_ready
if not exist "lib" mkdir "lib"
if not exist "tools" mkdir "tools"
if exist "tools\nuget.exe" goto :have_nuget
echo       downloading nuget.exe ...
call :download "https://dist.nuget.org/win-x86-commandline/v4.9.4/nuget.exe"
if not exist "tools\nuget.exe" call :download "https://dist.nuget.org/win-x86-commandline/latest/nuget.exe"
if not exist "tools\nuget.exe" goto :no_nuget
:have_nuget
set "JSONDLL="
for %%V in (8.0.3 6.0.8 9.0.1 7.0.1) do if not defined JSONDLL call :try_json %%V
if not defined JSONDLL goto :no_json
echo       using %JSONDLL%
copy /y "%JSONDLL%" "lib\Newtonsoft.Json.dll" >nul
:json_ready

echo.
echo [3/4] Building %CONFIG% / %PLATFORM% ...
"%MSBUILD%" "NotPipeWP.csproj" /nologo /verbosity:minimal /t:Rebuild /p:Configuration=%CONFIG% /p:Platform=%PLATFORM%
if errorlevel 1 goto :build_failed

echo.
echo [4/4] Collecting the .xap ...
set "XAP="
for /f "delims=" %%F in ('dir /b /s "Bin\%CONFIG%\*.xap" 2^>nul') do set "XAP=%%F"
if not defined XAP goto :no_xap
copy /y "%XAP%" "NotPipeWP.xap" >nul
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\patch8.ps1" "%~dp0NotPipeWP.xap"
if errorlevel 1 echo       WARNING: could not mark the xap as 8.0 - it may not install with CMD Injector.
echo       %~dp0NotPipeWP.xap
echo.
echo BUILD OK.

if defined DEPLOY goto :do_deploy
echo Install it with deploy.bat (phone connected by USB, unlocked, developer mode on).
exit /b 0

:do_deploy
call "%~dp0deploy.bat"
exit /b %errorlevel%

:no_msbuild
echo.
echo ERROR: MSBuild 12.0 / 14.0 not found. Install Visual Studio 2013 or 2015
echo        with "Windows Phone 8.1" tools, or set MSBUILD_PATH to your MSBuild.exe.
echo        (Visual Studio 2017+ cannot build Windows Phone 8.1 Silverlight projects.)
exit /b 1

:no_nuget
echo.
echo ERROR: could not download nuget.exe. Download it manually from
echo        https://dist.nuget.org/win-x86-commandline/latest/nuget.exe
echo        and put it into the "tools" folder, or put Newtonsoft.Json.dll
echo        (portable-net40+sl5+wp80+win8 build) into the "lib" folder.
exit /b 1

:no_json
echo.
echo ERROR: no Silverlight/Windows Phone build of Newtonsoft.Json could be installed (versions tried: 8.0.3 6.0.8 9.0.1 7.0.1).
echo        Put a Silverlight/Windows Phone compatible Newtonsoft.Json.dll into "lib" manually.
exit /b 1

:build_failed
echo.
echo BUILD FAILED. Copy the error lines above (lines with "error") and send them to Claude.
exit /b 1

:no_xap
echo.
echo ERROR: build finished but no .xap was found under Bin\%CONFIG%.
exit /b 1

:download
powershell -NoProfile -ExecutionPolicy Bypass -Command "try { [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12 } catch {}; try { (New-Object Net.WebClient).DownloadFile('%~1','tools\nuget.exe') } catch { Remove-Item 'tools\nuget.exe' -ErrorAction SilentlyContinue }"
exit /b 0

:try_json
echo       trying Newtonsoft.Json %~1 ...
"tools\nuget.exe" install Newtonsoft.Json -Version %~1 -OutputDirectory "packages" -NonInteractive >nul 2>&1
for %%P in (sl5 wp80) do if not defined JSONDLL for /f "delims=" %%F in ('dir /b /s "packages\Newtonsoft.Json.%~1\Newtonsoft.Json.dll" 2^>nul ^| findstr /i "%%P"') do if not defined JSONDLL set "JSONDLL=%%F"
exit /b 0
