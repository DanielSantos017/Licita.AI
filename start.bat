@echo off
title Iniciar PdfProcessingSystem

echo Iniciando a API (Backend)...
start "Pdf API" cmd /k "cd PdfProcessingSystem.Api && dotnet run"

echo Iniciando o Worker (Processador PDF)...
start "Pdf Worker" cmd /k "cd PdfProcessingSystem.Worker && dotnet run"

echo Iniciando o Frontend (Next.js)...
start "Next.js Frontend" cmd /k "cd frontend && npm run dev"

echo ==============================================
echo Todos os servicos estao sendo iniciados!
echo ==============================================
echo.
echo As janelas de terminal foram abertas separadamente.
echo Abrindo o frontend no seu navegador padrao em 5 segundos...

timeout /t 5 >nul
start http://localhost:3000
