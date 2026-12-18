param([switch]$Assets,[switch]$Extract,[string]$Python="$env:USERPROFILE\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe")
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
if(Get-Process -Name '雪风桌宠' -ErrorAction SilentlyContinue | Where-Object {$_.Path -eq (Join-Path $root '雪风桌宠.exe')}) {throw '请先从托盘退出雪风桌宠，再重新编译。'}
if ($Extract -and -not $Assets){throw '重新提取时请同时使用 -Assets。'}
function Confirm-YukiBuildStep([string]$Step){if ($LASTEXITCODE -ne 0) {throw "$Step 失败，退出代码 $LASTEXITCODE"}}
Push-Location -LiteralPath $root
try {
    [void][System.IO.Directory]::CreateDirectory((Join-Path $root 'app'))
    [void][System.IO.Directory]::CreateDirectory((Join-Path $root 'build'))
    & 'C:\mingw64\bin\g++.exe' -std=c++17 -O3 '-msse4.1' -static -shared -s -o app/YukiRender.dll src/YukiRender.cpp; if($LASTEXITCODE -ne 0){throw 'compile failed'}
    if ($Assets){
        $py=$Python
        if(-not (Test-Path -LiteralPath $py)){throw '请使用 -Python 参数指定 Python 3.12 路径。'}
        if($Extract){& $py -X utf8 -B tools/extract.py; Confirm-YukiBuildStep '读取雪风资源'}
        if($Extract){& $py -X utf8 -B tools/fleet.py --extract; Confirm-YukiBuildStep '读取拉菲、标枪、绫波、明石、Z23 的 Live2D 与语音资源'}
        & $py -X utf8 -B tools/prepare.py; Confirm-YukiBuildStep '模型准备'
        & node tools/pack.mjs; Confirm-YukiBuildStep '动作构建'
        & $py -X utf8 -B tools/voice.py; Confirm-YukiBuildStep '语音'
        & $py -X utf8 -B tools/index.py; Confirm-YukiBuildStep '生成清单'
        & $py -X utf8 -B tools/fleet.py --covers --voices; Confirm-YukiBuildStep '生成其他角色的缩略图、语音与字幕'
        if ($Extract) { & $py -X utf8 -B tools/native_text.py --extract } else { & $py -X utf8 -B tools/native_text.py }
        Confirm-YukiBuildStep '原生字幕'
        & $py -X utf8 -B tools/check.py; Confirm-YukiBuildStep '模型预览'
        & $py -X utf8 -B tools/verify_all.py; Confirm-YukiBuildStep '逐帧检查'
    }
    $files=@('src\Engine.cs','src\Pet.cs','src\SmartTop.cs','src\Contact.cs','src\Resize.cs','src\HUD.cs','src\Library.cs','src\AutoStart.cs','src\Program.cs'); & 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe' /nologo /optimize+ /target:winexe /platform:x64 /codepage:65001 /win32icon:app\snow.ico /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Core.dll '/out:雪风桌宠.exe' $files; if ($LASTEXITCODE -ne 0) { throw 'build failed' }
    $proc=Start-Process -FilePath "$root\雪风桌宠.exe" -ArgumentList '--test' -WorkingDirectory $root -WindowStyle Hidden -Wait -PassThru;Get-Content -LiteralPath 'build/test.log' -Encoding UTF8; if($proc.ExitCode -ne 0){Get-Content -LiteralPath 'app/errors.log' -Encoding UTF8 -Tail 20;throw "test failed"}
} finally {
    Pop-Location
}
