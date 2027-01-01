# Runs ON the Windows target. Windows PowerShell 5.1 or PowerShell 7.
# Counterpart of remote-test.sh; keep the exit codes in sync:
#   10 could not get the zip onto this machine   11 could not extract it
#   12 dotnet not found                          13 wrong architecture
#   14 the -Filter value produced no test names   other: the exit status of `dotnet test`
param(
    [Parameter(Mandatory)][ValidateSet('pull', 'push')][string]$Transfer,
    [Parameter(Mandatory)][string]$HostUser,
    [Parameter(Mandatory)][string]$HostIp,
    [Parameter(Mandatory)][string]$ZipPath,
    [Parameter(Mandatory)][string]$ExpectArch,
    # Comma-separated test names ("Test1,Test2"), or a raw VSTest filter expression.
    [string]$Filter = ''
)

# Native commands report failure through $LASTEXITCODE, which is checked explicitly below.
# 'Stop' would turn harmless stderr output from scp/dotnet into terminating errors on PS 5.1.
$ErrorActionPreference = 'Continue'

$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
$env:DOTNET_CLI_USE_MSBUILD_SERVER = '0'
$env:MSBUILDDISABLENODEREUSE = '1'
$env:Path += ";$env:ProgramFiles\dotnet;$env:USERPROFILE\.dotnet"

$arch = switch ($env:PROCESSOR_ARCHITECTURE) {
    'AMD64' { 'x64' }
    'ARM64' { 'arm64' }
    default { $env:PROCESSOR_ARCHITECTURE.ToLower() }
}
Write-Output "== $([System.Environment]::OSVersion.VersionString)  (arch: $arch)"
if ($arch -ne $ExpectArch) {
    Write-Output "ERROR: workflow expects $ExpectArch but this machine is $arch (is the matrix entry / alias right?)"
    exit 13
}

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    Write-Output "ERROR: dotnet not found. PATH=$env:Path"
    exit 12
}
dotnet --info | Select-String -Pattern '^\s*(Version|OS Name|OS Version|RID):' | Select-Object -First 6 | ForEach-Object { $_.Line }

$repos = Join-Path $HOME 'repos'
New-Item -ItemType Directory -Force -Path $repos | Out-Null
Set-Location $repos

# Always start from a fresh copy so files deleted upstream can't linger and affect results.
Remove-Item -Recurse -Force -ErrorAction SilentlyContinue (Join-Path $repos 'SafePath'), (Join-Path $repos 'SafePath.zip')
if (Test-Path (Join-Path $repos 'SafePath')) {
    Write-Output "ERROR: could not remove the previous $repos\SafePath (files still locked by a leftover dotnet/testhost process?)"
    exit 11
}

$zip = Join-Path $repos 'SafePath.zip'
if ($Transfer -eq 'pull') {
    scp -q -o BatchMode=yes -o ConnectTimeout=15 -o ControlMaster=no -o ControlPath=none "${HostUser}@${HostIp}:${ZipPath}" $zip
    if ($LASTEXITCODE -ne 0) {
        Write-Output "ERROR: scp from the host failed. This machine needs key-based ssh access to the host (or use transfer=push)."
        exit 10
    }
}
else {
    $pushed = Join-Path $HOME 'SafePath.zip'
    if (-not (Test-Path $pushed)) {
        Write-Output "ERROR: $pushed was not pushed to this machine."
        exit 10
    }
    Move-Item -Force $pushed $zip
}

# tar (bsdtar) ships with Windows 10 1803+ and reads zips quickly; Expand-Archive is the fallback.
if (Get-Command tar -ErrorAction SilentlyContinue) {
    tar -xf $zip -C $repos
    $extracted = ($LASTEXITCODE -eq 0)
}
else {
    Expand-Archive -LiteralPath $zip -DestinationPath $repos -Force
    $extracted = $?
}
if (-not $extracted) {
    Write-Output "ERROR: could not extract SafePath.zip"
    exit 11
}
Remove-Item -Force $zip
Set-Location (Join-Path $repos 'SafePath')

# --- test filter -------------------------------------------------------------
# "Test1, Test2" -> FullyQualifiedName~Test1|FullyQualifiedName~Test2
$extraArgs = @()
if ($Filter.Trim()) {
    $f = $Filter.Trim()
    if ($f -match '[=~&| ]' -or $f -match '"') {
        # Already a VSTest filter expression: hand it to dotnet test unchanged.
        $vstestFilter = $f
    }
    else {
        $names = @($f -split ',' | ForEach-Object { $_.Trim() } | Where-Object { $_ })
        if ($names.Count -eq 0) {
            Write-Output "ERROR: -Filter '$Filter' contains no test names"
            exit 14
        }
        $vstestFilter = ($names | ForEach-Object { "FullyQualifiedName~$_" }) -join '|'
    }
    Write-Output "== test filter: $vstestFilter"
    # Splatting keeps an expression containing '|' or spaces in one argument.
    $extraArgs = @('--filter', $vstestFilter)
}

dotnet test SafePath.Tests\SafePath.Tests.csproj --nologo --logger "console;verbosity=normal" -p:UseSharedCompilation=false @extraArgs
$rc = $LASTEXITCODE

dotnet build-server shutdown *> $null
exit $rc
