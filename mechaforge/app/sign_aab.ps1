# 서명 안 된 AAB에 업로드 키로 서명한다. 비밀번호는 창에서 직접 입력하고 어디에도 저장하지 않는다.
# 쓰는 법:  powershell -ExecutionPolicy Bypass -File sign_aab.ps1 -Aab "받은파일.aab"
param(
  [Parameter(Mandatory = $true)][string]$Aab,
  [string]$Keystore = "$HOME\keys\mechascrap-upload.jks",
  [string]$JdkBin = "$HOME\Android\jdk17\bin"
)
$ErrorActionPreference = 'Stop'
foreach ($f in $Aab, $Keystore, "$JdkBin\jarsigner.exe") { if (-not (Test-Path $f)) { throw "파일이 없어요: $f" } }
$src = (Resolve-Path $Aab).Path
$out = [IO.Path]::Combine([IO.Path]::GetDirectoryName($src), [IO.Path]::GetFileNameWithoutExtension($src) + '-signed.aab')
& "$JdkBin\jarsigner.exe" -keystore $Keystore -sigalg SHA256withRSA -digestalg SHA-256 -signedjar $out $src upload
if ($LASTEXITCODE -ne 0) { throw '서명에 실패했어요. 비밀번호와 키 파일을 확인하세요.' }
& "$JdkBin\keytool.exe" -printcert -jarfile $out
Write-Host "완료: $out"
