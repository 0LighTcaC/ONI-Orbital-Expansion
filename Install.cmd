@echo off
setlocal
cd /d "%~dp0"
set "dest=%USERPROFILE%\Documents\Klei\OxygenNotIncluded\mods\local\SpaceIndustry"
if not exist "%USERPROFILE%\Documents\Klei\OxygenNotIncluded\mods\local" goto fail
if exist "%dest%" (
 echo SpaceIndustry already exists. No files were changed.
 pause
 exit /b 1
)
for %%F in (SpaceIndustry.dll mod.yaml mod_info.yaml) do if not exist "SpaceIndustry\%%F" goto fail
mkdir "%dest%" || goto fail
for %%F in (SpaceIndustry.dll mod.yaml mod_info.yaml) do (
 copy /b "SpaceIndustry\%%F" "%dest%\%%F" >nul || goto fail
 fc /b "SpaceIndustry\%%F" "%dest%\%%F" >nul || goto fail
)
xcopy "%~dp0SpaceIndustry\anim" "%dest%\anim\" /e /i /y /v >nul || goto fail
echo SpaceIndustry 2.0.3 installed and verified.
pause
exit /b 0
:fail
echo Installation failed. Check the extracted files and destination.
pause
exit /b 1
