param([Parameter(Mandatory=$true)][string]$GamePath)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
    $sdk = Join-Path $GamePath 'ScriptHookDotNet.asi'
    if (!(Test-Path -LiteralPath $sdk)) { throw "Installed SDK missing: $sdk" }
    New-Item -ItemType Directory -Force dist | Out-Null
    $sources = @(Get-ChildItem src -Recurse -Filter '*.cs' | ForEach-Object FullName)
    & $compiler /nologo /target:library /platform:x86 /unsafe+ /optimize+ /warnaserror+ /out:dist\PayNSprayOverhaul.net.dll "/reference:$sdk" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll $sources
    if ($LASTEXITCODE -ne 0) { throw 'Compilation failed' }
    Copy-Item -LiteralPath config\PayNSprayOverhaul.ini -Destination dist\PayNSprayOverhaul.ini
    Get-FileHash -LiteralPath $sdk,dist\PayNSprayOverhaul.net.dll | Format-List | Out-String | Set-Content dist\BUILD-HASHES.txt
} finally { Pop-Location }

