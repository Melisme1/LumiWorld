param(
    # Mã phiên bản asset gắn vào ?v= của CSS/JS trong HTML. Sửa CSS/JS thì tăng số này và
    # sửa cùng số trong các dòng import "./x.js?v=..." của assets/js (để trình duyệt không giữ bản cũ 7 ngày).
    [string]$Version = "12",
    [string]$Root = (Join-Path $PSScriptRoot "..\..\src\Lumi.Api\wwwroot"),
    # Địa chỉ website khi đã có tên miền (vd https://lumiworld.example): canonical, og:url, og:image thành link
    # đầy đủ và tạo thêm sitemap.xml. Để trống thì dùng đường dẫn tương đối (chạy được ở mọi máy/tunnel),
    # nhưng Facebook/Zalo cần link đầy đủ để hiện ảnh chia sẻ.
    [string]$SiteUrl = ""
)
# Ghép các trang website trong wwwroot từ layout.html (menu, footer dùng chung) và nội dung từng trang.
#   powershell -File D:\Lumi\tools\site\build-site-pages.ps1            (ghi đè các file HTML trong wwwroot)
#   powershell -File D:\Lumi\tools\site\build-site-pages.ps1 -Version 3
# pages\<tên>.html : dòng "@KEY giá trị" (PATH, TITLE, DESC, SCRIPT, NOINDEX, LAYOUT), rồi dòng "---", rồi nội dung <main>.
#                    Phần sau dòng "===AFTER===" đặt sau </main> (hộp thoại...).
# stubs.txt        : trang khung "Sắp ra mắt", mỗi dòng: slug|icon|tiêu đề|mô tả|đoạn văn|ghi chú (có thể trống)
# Sửa menu hay footer: sửa layout.html rồi chạy lại script. Không sửa tay HTML trong wwwroot (sẽ bị ghi đè).
#   powershell -File D:\Lumi\tools\site\build-site-pages.ps1 -Version 5 -SiteUrl https://lumiworld.example
# File này lưu UTF-8 có BOM để Windows PowerShell 5.1 đọc đúng tiếng Việt.
$ErrorActionPreference = "Stop"
$here = $PSScriptRoot
$utf8 = New-Object System.Text.UTF8Encoding($false)
$layout = [IO.File]::ReadAllText((Join-Path $here "layout.html"), $utf8).Replace("`r`n", "`n")
# @LAYOUT focus: trang một việc mở từ game (xem quảng cáo), không menu, tài khoản hay footer đầy đủ
$focusLayout = [IO.File]::ReadAllText((Join-Path $here "layout-focus.html"), $utf8).Replace("`r`n", "`n")
$Root = [IO.Path]::GetFullPath($Root)
$SiteUrl = $SiteUrl.TrimEnd("/")
$indexed = New-Object System.Collections.Generic.List[string]

function Escape-Attr([string]$s) { return $s.Replace("&amp;", "&").Replace("&", "&amp;").Replace("`"", "&quot;").Replace("<", "&lt;") }

# Canonical, Open Graph, Twitter Card cho từng trang (trang 404 không có canonical)
function Seo-Tags($meta) {
    $path = $meta["PATH"]
    if ($path -eq "404.html") { return "" }
    $urlPath = "/" + ($path -replace "index\.html$", "")
    if (-not $meta["NOINDEX"]) { $indexed.Add($urlPath) }
    $title = Escape-Attr $meta["TITLE"]
    $desc = Escape-Attr $meta["DESC"]
    $url = "$SiteUrl$urlPath"
    $image = "$SiteUrl/assets/img/og-cover.jpg"
    return "<link rel=`"canonical`" href=`"$url`">`n" +
        "<meta property=`"og:type`" content=`"website`">`n" +
        "<meta property=`"og:site_name`" content=`"LumiWorld`">`n" +
        "<meta property=`"og:locale`" content=`"vi_VN`">`n" +
        "<meta property=`"og:title`" content=`"$title`">`n" +
        "<meta property=`"og:description`" content=`"$desc`">`n" +
        "<meta property=`"og:url`" content=`"$url`">`n" +
        "<meta property=`"og:image`" content=`"$image`">`n" +
        "<meta property=`"og:image:width`" content=`"1200`">`n" +
        "<meta property=`"og:image:height`" content=`"630`">`n" +
        "<meta property=`"og:image:alt`" content=`"Creation Lab trong game LumiWorld`">`n" +
        "<meta name=`"twitter:card`" content=`"summary_large_image`">`n"
}

function Write-Page($meta, $main, $after) {
    $robots = ""
    if ($meta["NOINDEX"]) { $robots = "<meta name=`"robots`" content=`"noindex`">`n" }
    $template = if ($meta["LAYOUT"] -eq "focus") { $focusLayout } else { $layout }
    $html = $template.Replace("{{TITLE}}", $meta["TITLE"]).Replace("{{DESC}}", $meta["DESC"]).Replace("{{ROBOTS}}", $robots).Replace("{{SEO}}", (Seo-Tags $meta)).Replace("{{SCRIPT}}", $meta["SCRIPT"]).Replace("{{MAIN}}", $main.TrimEnd()).Replace("{{AFTER}}", $after)
    $html = $html.Replace("{{V}}", $Version)
    $html = $html -replace '/assets/js/(home|guide)\.js\?v=\d+', '/assets/js/$1.js?v=25'
    $html = $html -replace '/assets/js/watch-ad\.js\?v=\d+', '/assets/js/watch-ad.js?v=25'
    $target = Join-Path $Root $meta["PATH"]
    New-Item -ItemType Directory -Force (Split-Path -Parent $target) | Out-Null
    [IO.File]::WriteAllText($target, $html, $utf8)
    Write-Output $meta["PATH"]
}

foreach ($file in Get-ChildItem (Join-Path $here "pages") -Filter *.html | Sort-Object Name) {
    $text = [IO.File]::ReadAllText($file.FullName, $utf8).Replace("`r`n", "`n")
    $parts = $text -split "`n---`n", 2
    $meta = @{}
    foreach ($line in $parts[0] -split "`n") {
        if ($line -match '^@(\w+) (.*)$') { $meta[$Matches[1]] = $Matches[2] }
    }
    $body = $parts[1] -split "===AFTER===`n", 2
    $after = ""
    if ($body.Count -gt 1) { $after = $body[1] }
    Write-Page $meta $body[0] $after
}

$stubs = Join-Path $here "stubs.txt"
if (Test-Path $stubs) {
    foreach ($line in [IO.File]::ReadAllLines($stubs, $utf8)) {
        if (-not $line.Trim()) { continue }
        $f = $line.Split("|")
        $extra = ""
        if ($f[5]) { $extra = "    <p class=`"legal-summary`">$($f[5])</p>`n" }
        $main = @"
  <section class="glass-card soon-card" aria-labelledby="pageTitle">
    <div class="hex-icon" aria-hidden="true">$($f[1])</div>
    <div class="section-eyebrow">Sắp ra mắt</div>
    <h1 id="pageTitle" class="section-title">$($f[2])</h1>
    <p class="section-sub">$($f[4])</p>
$extra    <div class="card-actions">
      <a class="btn btn-primary" href="/">Về trang chủ</a>
      <a class="btn btn-ghost" href="/huong-dan/">Xem hướng dẫn</a>
    </div>
  </section>
"@
        $meta = @{ PATH = "$($f[0])/index.html"; TITLE = "$($f[2]) — LumiWorld"; DESC = $f[3]; SCRIPT = "session.js" }
        Write-Page $meta $main.Replace("`r`n", "`n") ""
    }
}

# sitemap.xml chỉ tạo khi biết tên miền (sitemap cần link đầy đủ); robots.txt trỏ tới nó
$robotsFile = Join-Path $Root "robots.txt"
if ($SiteUrl) {
    $items = ($indexed | Sort-Object | ForEach-Object { "  <url><loc>$SiteUrl$_</loc></url>" }) -join "`n"
    $xml = "<?xml version=`"1.0`" encoding=`"UTF-8`"?>`n<urlset xmlns=`"http://www.sitemaps.org/schemas/sitemap/0.9`">`n$items`n</urlset>`n"
    [IO.File]::WriteAllText((Join-Path $Root "sitemap.xml"), $xml, $utf8)
    Write-Output "sitemap.xml"
    if (Test-Path $robotsFile) {
        $robotsText = ([IO.File]::ReadAllText($robotsFile, $utf8) -replace "(?m)^Sitemap:.*\n?", "").TrimEnd() + "`nSitemap: $SiteUrl/sitemap.xml`n"
        [IO.File]::WriteAllText($robotsFile, $robotsText, $utf8)
    }
}
