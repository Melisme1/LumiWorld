# Use on a fresh copy of the static portal, before publishing the game.
param([Parameter(Mandatory)][string]$Portal,[Parameter(Mandatory)][string]$Release,
      [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version,
      [Parameter(Mandatory)][datetime]$Date,[string]$PreviousPortal)
$ErrorActionPreference='Stop'
$base="$Portal/public"
$path="/launcher/$Version/LumiWorldSetup.exe"
$exe=Get-Item -LiteralPath "$Release/public$path"
$sha=(Get-FileHash $exe.FullName -Algorithm SHA256).Hash
$size=($exe.Length/1e6).ToString('0.0',[cultureinfo]'vi-VN')+' MB'
if((Get-Content "$base/assets/js/release-config.js" -Raw).Trim() -ne 'export const snapshot = null;'){throw 'Existing game feed, stop.'}
if((Test-Path "$base/launcher") -or (Test-Path "$base/channels")){throw 'Expected a clean staging folder.'}
$channel=Get-Content "$Release/public/channels/launcher.json" -Raw | ConvertFrom-Json
$policy=[Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($channel.payload))|ConvertFrom-Json
if($policy.waitingForGame -or $policy.preview -or $policy.version -ne $Version){throw 'Wrong channel.'}
$null=New-Item -ItemType Directory -Path "$base/launcher/$Version","$base/channels"
Copy-Item $exe.FullName "$base$path"
Copy-Item "$Release/public/channels/launcher.json" "$base/channels/"
$config=Get-Content "$Release/config/feed.json" -Raw | ConvertFrom-Json
Copy-Item "$Release/config/feed.json" "$Portal/distribution.json"
Copy-Item "$PSScriptRoot/vercel-launcher.mjs" "$Portal/vercel-launcher.mjs"
$previous=@{}
if($PreviousPortal){
    $setups=Get-ChildItem "$PreviousPortal/public/launcher" -Recurse -File -Filter LumiWorldSetup.exe
    foreach($old in $setups){
        if($old.Directory.Name -eq $Version){throw 'Choose a new launcher version.'}
        $previous[$old.Directory.Name]=(Get-FileHash $old.FullName).Hash.ToLowerInvariant()
    }
}
$previous|ConvertTo-Json|Set-Content "$Portal/previous-setups.json" -Encoding utf8
$js=[IO.File]::ReadAllText("$PSScriptRoot/game-channel.js").Replace('__PUBLIC_KEY__',$config.publicKey)
[IO.File]::WriteAllText("$base/assets/js/game-channel.js",$js)
foreach($file in Get-ChildItem $base -Recurse -File -Filter '*.html'){
    $html=[IO.File]::ReadAllText($file.FullName)
    $page=$html.Replace('href="/tai-game/">Tải game</a>','href="/tai-game/">Tải launcher</a>')
    $page=$page.Replace('LumiWorld cho Windows 64-bit','LumiWorld Launcher cho Windows 64-bit')
    if($file.FullName -eq (Get-Item "$base/index.html").FullName){
        $page=$page.Replace('⬇ Tải LumiWorld (PC)','⬇ Tải launcher (PC)').Replace('tải bản PC','tải launcher')
        $page=$page.Replace('Bản phát hành Windows','Launcher cho Windows').Replace('Cấu hình đề nghị','Cấu hình game dự kiến')
        $page=$page.Replace('Bản PC đang được hoàn thiện. Bạn có thể tạo tài khoản và xem hướng dẫn chơi trước.',"Bạn có thể cài launcher trước ($size). Game chưa phát hành. Khi có bản game, hãy mở lại launcher để cập nhật.")
        $page=$page.Replace('id="homeVersion">Sắp ra mắt','id="homeVersion">'+$Version)
        $page=$page.Replace('↓ Tải launcher cho Windows','Tải launcher cho Windows →')
    }
    if($file.FullName -eq (Get-Item "$base/tai-game/index.html").FullName){
        $page=$page.Replace('Tải LumiWorld cho PC','Tải launcher cho PC').Replace('Tải bộ cài LumiWorld cho','Tải bộ cài LumiWorld Launcher cho')
        $page=$page.Replace('Theo dõi thông tin phát hành và cấu hình máy đề xuất.','Cài launcher trước để nhận bản cập nhật khi LumiWorld phát hành.')
        $page=$page.Replace('Bản Windows đang được hoàn thiện. Bạn có thể đăng ký tài khoản trước.','Bộ cài chỉ gồm launcher. Game chưa phát hành nên bạn chưa thể đăng nhập hoặc chơi trong launcher.')
        $page=$page.Replace('id="dlVersion">—','id="dlVersion">'+$Version).Replace('id="dlDate">—','id="dlDate">'+$Date.ToString('dd/MM/yyyy')).Replace('id="dlSize">—','id="dlSize">'+$size)
        $page=$page -replace '(?m)^.*id="(gameSize|installedSize)".*\r?\n',''
        $page=$page.Replace('href="/tai-game/" rel="noopener" hidden','href="'+$path+'" download="LumiWorldSetup.exe" rel="noopener"')
        $page=$page.Replace('id="dlSoon"','id="dlSoon" hidden').Replace('id="dlHashBox" class="hash-box" hidden','id="dlHashBox" class="hash-box"')
        $page=$page.Replace('id="dlSha" class="hash-value"></code>','id="dlSha" class="hash-value">'+$sha+'</code>')
        $page=$page.Replace('Cấu hình tối thiểu','Cấu hình game dự kiến').Replace('Cài đặt trong ba bước','Cách cài launcher')
        $page=$page.Replace('Tải và mở <strong>LumiWorldSetup.exe</strong>. Launcher sẽ tạo lối tắt trên máy.','Tải <strong>LumiWorldSetup.exe</strong> và kiểm tra mã SHA-256 bên dưới trước khi mở.')
        $page=$page.Replace('Mở launcher, chọn thư mục có đủ dung lượng và bấm <strong>Cài game</strong>. Bạn có thể tạm dừng và tải tiếp.','Mở bộ cài. Sau khi cài xong, launcher sẽ báo <strong>Game chưa phát hành</strong>.')
        $page=$page.Replace('Sau khi kiểm tra xong, bấm <strong>Chơi</strong> và đăng nhập bằng tài khoản LumiWorld.','Khi game ra mắt, mở lại launcher hoặc bấm <strong>Kiểm tra lại</strong> để nhận bản cập nhật.')
        if(!$page.Contains($sha) -or !$page.Contains($path)){throw 'Download template changed.'}
    }
    if($page.Contains('id="homeDownload"') -or $page.Contains('id="dlButton"')){
        $page=$page.Replace('</head>','<script type="module" src="/assets/js/game-channel.js?v='+$Version+'"></script></head>')
        $page=$page.Replace('Phiên bản: <strong','Launcher: <strong')
        $page=$page.Replace('Mở bộ cài. Sau khi cài xong, launcher sẽ báo <strong>Game chưa phát hành</strong>.','Mở bộ cài. Launcher sẽ kiểm tra bản game mới nhất khi khởi động.')
        $page=$page.Replace('Khi game ra mắt, mở lại launcher hoặc bấm <strong>Kiểm tra lại</strong> để nhận bản cập nhật.','Chọn <strong>Cài game</strong> nếu đã có bản phát hành. Nếu chưa, hãy quay lại sau và bấm <strong>Kiểm tra lại</strong>.')
        $page=$page.Replace('Cài launcher trước để nhận bản cập nhật khi LumiWorld phát hành.','Dùng launcher để cài đặt, cập nhật và sửa game.')
    }
    if($html -ne $page){[IO.File]::WriteAllText($file.FullName,$page)}
}
$vercel=Get-Content "$Portal/vercel.json" -Raw|ConvertFrom-Json
$vercel | Add-Member -NotePropertyName buildCommand -NotePropertyValue 'node vercel-launcher.mjs' -Force
$vercel | Add-Member -NotePropertyName rewrites -NotePropertyValue @(@{source='/channels/stable.json';destination=($config.gameOrigin+'channels/stable.json')}) -Force
$vercel.headers+=@(
    @{source='/channels/stable.json';headers=@(@{key='Cache-Control';value='no-store'})},
    @{source='/launcher/:version/LumiWorldSetup.exe';headers=@(@{key='Content-Disposition';value='attachment; filename="LumiWorldSetup.exe"'},@{key='Content-Type';value='application/octet-stream'})},
    @{source='/channels/launcher.json';headers=@(@{key='Cache-Control';value='no-store'})}
)
$vercel | ConvertTo-Json -Depth 8 | Set-Content "$Portal/vercel.json" -Encoding utf8
