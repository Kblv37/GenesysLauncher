# publish-win-x64.ps1
# Генерация self-contained сборки GenesysLauncher для win-x64

$ErrorActionPreference = "Stop"

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Definition
$projectDir = Split-Path -Parent $scriptDir
$outputDir = Join-Path $projectDir "publish\win-x64"
$envExample = Join-Path $projectDir ".env.example"

Write-Host "GenesysLauncher — publish win-x64" -ForegroundColor Cyan
Write-Host ""

# Очистка
if (Test-Path $outputDir)
{
    Write-Host "Очистка $outputDir..." -ForegroundColor Yellow
    Remove-Item $outputDir -Recurse -Force
}

# Publish
Write-Host "Сборка Release..." -ForegroundColor Yellow
dotnet publish $projectDir `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:PublishTrimmed=false `
    -p:DebugType=None `
    -p:DebugSymbols=false `
    -o $outputDir

if ($LASTEXITCODE -ne 0)
{
    Write-Host "Ошибка сборки!" -ForegroundColor Red
    exit 1
}

# Копирование .env.example
if (Test-Path $envExample)
{
    Copy-Item $envExample (Join-Path $outputDir ".env.example")
    Write-Host "Скопирован .env.example" -ForegroundColor Green
}

# Создание папки Genesys SIP Phone
$genesysDir = Join-Path $outputDir "Genesys SIP Phone"
if (-not (Test-Path $genesysDir))
{
    New-Item -ItemType Directory -Path $genesysDir | Out-Null
    Write-Host "Создана папка Genesys SIP Phone\" -ForegroundColor Green
}

# Структура
Write-Host ""
Write-Host "Готовая структура:" -ForegroundColor Cyan
Write-Host "$outputDir"
Write-Host ""

Get-ChildItem $outputDir | ForEach-Object {
    if ($_.PSIsContainer)
    {
        Write-Host "  $($_.Name)\" -ForegroundColor White
        Get-ChildItem $_.FullName | ForEach-Object {
            if ($_.PSIsContainer)
            {
                Write-Host "    $($_.Name)\" -ForegroundColor Gray
            }
            else
            {
                Write-Host "    $($_.Name)" -ForegroundColor Gray
            }
        }
    }
    else
    {
        Write-Host "  $($_.Name)" -ForegroundColor White
    }
}

Write-Host ""
Write-Host "Готово: $outputDir" -ForegroundColor Green
Write-Host ""
Write-Host "Для.office:" -ForegroundColor Yellow
Write-Host "  1. Скопировать папку publish\win-x64 целиком"
Write-Host "  2. Переименовать .env.example в .env"
Write-Host "  3. Заполнить SERVER_HOST, SERVER_PORT"
Write-Host "  4. Положить папку Genesys SIP Phone рядом с GenesysLauncher.exe"
