@echo off
title CmsSignage Hub - keep this window open
cd /d "%~dp0server"
where node >nul 2>&1
if errorlevel 1 (
  echo.
  echo Node.js was not found on this PC.
  echo Please install it first from https://nodejs.org  ^(LTS version^)
  echo Then double-click this file again.
  echo.
  pause
  exit /b 1
)
node server.js
pause
