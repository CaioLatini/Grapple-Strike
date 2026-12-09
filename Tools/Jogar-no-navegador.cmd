@echo off
rem Abre o Grapple Strike no navegador (servidor local na porta 8080). Feche esta janela para parar.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0serve-web.ps1" %*
