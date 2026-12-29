@echo off
cd /d "%~dp0"
python -B scripts\publish.py --new %*
if errorlevel 1 (echo Release not completed. & pause & exit /b 1)
echo Finished.
pause
