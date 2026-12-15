# ./play from PowerShell: runs the sh script ./play beside it under Git's bash (its header says what it does).
$git = Get-Command git -ErrorAction SilentlyContinue
$bash = if ($git) { Join-Path (Split-Path (Split-Path $git.Source)) 'bin\bash.exe' }
if (-not $bash -or -not (Test-Path $bash)) { $bash = 'bash' }
& $bash (Join-Path $PSScriptRoot 'play') @args
exit $LASTEXITCODE
