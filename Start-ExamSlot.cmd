@echo off
setlocal
cd /d "%~dp0"
docker info >nul 2>&1
if errorlevel 1 (
  echo Start Docker Desktop first, then reopen this file.
  pause
  exit /b 1
)
set "POOLER_HOST=aws-1-ap-south-1.pooler.supabase.com"
set "PROJECT_REF=qmfdjkqcqmfykiatwypx"
set "COMPOSE_DISABLE_ENV_FILE=1"
powershell.exe -NoProfile -Command ^
 "$ErrorActionPreference='Stop';" ^
 "function ReadSecret($label) { $secure=Read-Host $label -AsSecureString; return [System.Net.NetworkCredential]::new('', $secure).Password };" ^
 "$env:APP_DB_PASSWORD=ReadSecret 'Paste the NEW examslot_app password from Supabase and press Enter';" ^
 "if ($env:APP_DB_PASSWORD -notmatch '^[a-fA-F0-9]{64}$') { throw 'Expected the 64-character generated app password.' };" ^
 "$bytes=New-Object byte[] 48; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes); $env:JWT_KEY=[Convert]::ToBase64String($bytes);" ^
 "$env:ADMIN_EMAIL=Read-Host 'First setup only - enter admin Gmail address. Otherwise press Enter';" ^
 "$env:ADMIN_PASSWORD=''; if ($env:ADMIN_EMAIL) { if ($env:ADMIN_EMAIL -notmatch '^[a-z0-9._+-]+@gmail[.]com$') {throw 'Enter a Gmail address'}; $env:ADMIN_PASSWORD=ReadSecret 'Choose a separate admin password (12 or more characters)'; if ($env:ADMIN_PASSWORD.Length -lt 12) {throw 'Admin password too short'} };" ^
 "$argsList=@('compose','-p','examslot-team','-f','compose.supabase.yaml');" ^
 "try { docker @argsList up --build -d; if ($LASTEXITCODE -ne 0) {throw 'Build or startup failed'};" ^
 "for ($i=0; $i -lt 45; $i++) { Start-Sleep 2; $id=docker @argsList ps -q web; if (!$id) {break}; $ready=docker logs $id 2>&1 | Select-String 'Now listening on'; if ($ready) {Write-Host 'ExamSlot started. Keep this window open.'; Start-Process 'http://localhost:8080'; Read-Host 'Press Enter to stop ExamSlot'; exit 0} }; throw 'Startup failed. Check your app password, network and Supabase project status.' } finally {docker @argsList down}"
if errorlevel 1 pause
