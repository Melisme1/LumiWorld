param(
    # Mã phiên bản asset gắn vào ?v= của CSS/JS trong HTML. Sửa CSS/JS thì tăng số này và
    # sửa cùng số trong các dòng import "./x.js?v=..." của assets/js (để trình duyệt không giữ bản cũ 7 ngày).
    [string]$Version = "30",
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
# i18n\en.json     : bản tiếng Anh cho mọi khoá; i18n\vi.json: chuỗi tiếng Việt chỉ dùng trong JS (thông báo, lỗi).
#                    Chữ tiếng Việt của data-i18n / data-i18n-attr và @TITLE/@DESC lấy thẳng từ trang nguồn.
#                    Script ghi assets\js\i18n\vi.js + en.js và dừng nếu hai bên lệch khoá (xem Build-I18n).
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

# ---------------------------------------------------------------- Song ngữ (i18n)
# Mỗi khoá chỉ có một nguồn: tiếng Việt ở trang nguồn (hoặc i18n\vi.json cho chuỗi JS), tiếng Anh ở i18n\en.json.
$viStrings = [ordered]@{}
$viSource = @{}
function Page-Id([string]$path) { return ($path -replace '/index\.html$', '' -replace '\.html$', '') }
function Norm-Text([string]$s) { return ($s -replace '\s+', ' ').Trim() }
function Add-Vi([string]$key, [string]$text, [string]$where) {
    if ($viStrings.Contains($key)) {
        if ($viStrings[$key] -cne $text) { throw "i18n: key $key has different Vietnamese text in $where and $($viSource[$key])" }
        return
    }
    $viStrings[$key] = $text
    $viSource[$key] = $where
}
function Collect-Meta([string]$page, $meta) {
    Add-Vi "meta.$page.title" ([Net.WebUtility]::HtmlDecode($meta["TITLE"])) $meta["PATH"]
    if ($meta["DESC"]) { Add-Vi "meta.$page.desc" ([Net.WebUtility]::HtmlDecode($meta["DESC"])) $meta["PATH"] }
}
# data-i18n="khoa": nội dung thẻ (khoá đuôi _html giữ thẻ con); data-i18n-attr="thuoc-tinh:khoa;...": giá trị thuộc tính
function Collect-Strings([string]$html, [string]$where) {
    $opts = [Text.RegularExpressions.RegexOptions]::Singleline
    $elements = [regex]::Matches($html, '<(?<tag>[a-zA-Z][a-zA-Z0-9]*)\b[^>]*?\sdata-i18n="(?<key>[^"]+)"[^>]*>(?<body>.*?)</\k<tag>>', $opts)
    foreach ($m in $elements) {
        $key = $m.Groups["key"].Value
        $tag = $m.Groups["tag"].Value
        $body = $m.Groups["body"].Value
        if ($body -match "<$tag[\s>]") { throw "i18n: $key in $where wraps a nested <$tag>; move data-i18n to an inner element" }
        if ($key.EndsWith("_html")) { Add-Vi $key (Norm-Text $body) $where; continue }
        if ($body.Contains("<")) { throw "i18n: $key in $where contains markup; name the key ..._html" }
        Add-Vi $key (Norm-Text ([Net.WebUtility]::HtmlDecode($body))) $where
    }
    $marked = [regex]::Matches($html, '\sdata-i18n="').Count
    if ($marked -ne $elements.Count) { throw "i18n: $where has a data-i18n element the build could not read (self-closing or unclosed tag)" }
    foreach ($m in [regex]::Matches($html, '<[a-zA-Z][^>]*?\sdata-i18n-attr="(?<pairs>[^"]+)"[^>]*>')) {
        foreach ($pair in $m.Groups["pairs"].Value.Split(";")) {
            $parts = $pair.Split(":")
            if ($parts.Count -ne 2) { throw "i18n: bad data-i18n-attr '$pair' in $where" }
            $attr = $parts[0].Trim(); $key = $parts[1].Trim()
            $value = [regex]::Match($m.Value, "\s$([regex]::Escape($attr))=""(?<v>[^""]*)""")
            if (-not $value.Success) { throw "i18n: $key in $where names attribute $attr that the tag does not have" }
            Add-Vi $key (Norm-Text ([Net.WebUtility]::HtmlDecode($value.Groups["v"].Value))) $where
        }
    }
}
function Read-Dict([string]$file) {
    $dict = [ordered]@{}
    $obj = [IO.File]::ReadAllText($file, $utf8) | ConvertFrom-Json
    foreach ($p in $obj.PSObject.Properties) { $dict[$p.Name] = [string]$p.Value }
    return $dict
}
function Js-String([string]$s) {
    $sb = New-Object Text.StringBuilder
    [void]$sb.Append('"')
    foreach ($c in $s.ToCharArray()) {
        switch ($c) {
            '"' { [void]$sb.Append('\"') }
            '\' { [void]$sb.Append('\\') }
            "`n" { [void]$sb.Append('\n') }
            "`r" { [void]$sb.Append('\r') }
            "`t" { [void]$sb.Append('\t') }
            default { if ([int]$c -lt 32 -or [int]$c -eq 0x2028 -or [int]$c -eq 0x2029) { [void]$sb.AppendFormat('\u{0:x4}', [int]$c) } else { [void]$sb.Append($c) } }
        }
    }
    [void]$sb.Append('"')
    return $sb.ToString()
}
function Write-Dict($dict, [string]$file) {
    $lines = foreach ($k in $dict.Keys) { "  $(Js-String $k): $(Js-String $dict[$k])" }
    $text = "// Tạo bởi tools/site/build-site-pages.ps1. Không sửa tay.`nexport default {`n" + ($lines -join ",`n") + "`n};`n"
    New-Item -ItemType Directory -Force (Split-Path -Parent $file) | Out-Null
    [IO.File]::WriteAllText($file, $text, $utf8)
}
function Build-I18n {
    $jsOnly = Read-Dict (Join-Path $here "i18n\vi.json")
    foreach ($k in $jsOnly.Keys) { Add-Vi $k $jsOnly[$k] "i18n\vi.json" }
    $en = Read-Dict (Join-Path $here "i18n\en.json")
    $missing = @($viStrings.Keys | Where-Object { -not $en.Contains($_) })
    $extra = @($en.Keys | Where-Object { -not $viStrings.Contains($_) })
    if ($missing.Count -or $extra.Count) {
        # Giúp người dịch: các khoá còn thiếu kèm bản tiếng Việt, ghi ra file nháp cạnh en.json (không dùng khi chạy)
        if ($missing.Count) {
            $draft = [ordered]@{}
            foreach ($k in $missing) { $draft[$k] = $viStrings[$k] }
            Write-Dict $draft (Join-Path $here "i18n\missing-en.draft.js")
        }
        throw "i18n: en.json is out of step. Missing: $($missing -join ', ')  Unused: $($extra -join ', ')"
    }
    # Same key order in both files, so a diff of vi.js and en.js lines up
    $enOrdered = [ordered]@{}
    foreach ($k in $viStrings.Keys) { $enOrdered[$k] = $en[$k] }
    Write-Dict $viStrings (Join-Path $Root "assets\js\i18n\vi.js")
    Write-Dict $enOrdered (Join-Path $Root "assets\js\i18n\en.js")
    Write-Output "assets/js/i18n/vi.js + en.js ($($viStrings.Count) keys)"
}

function Write-Page($meta, $main, $after) {
    $robots = ""
    if ($meta["NOINDEX"]) { $robots = "<meta name=`"robots`" content=`"noindex`">`n" }
    $template = if ($meta["LAYOUT"] -eq "focus") { $focusLayout } else { $layout }
    $page = Page-Id $meta["PATH"]
    Collect-Meta $page $meta
    $html = $template.Replace("{{PAGE}}", $page).Replace("{{TITLE}}", $meta["TITLE"]).Replace("{{DESC}}", $meta["DESC"]).Replace("{{ROBOTS}}", $robots).Replace("{{SEO}}", (Seo-Tags $meta)).Replace("{{SCRIPT}}", $meta["SCRIPT"]).Replace("{{MAIN}}", $main.TrimEnd()).Replace("{{AFTER}}", $after)
    $html = $html.Replace("{{V}}", $Version)
    Collect-Strings $html $meta["PATH"]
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

# Trang viết tay trong wwwroot (không qua layout): chỉ đọc chuỗi để đưa vào từ điển
foreach ($static in @(@{ PATH = "topup/index.html"; PAGE = "topup" }, @{ PATH = "watch-ad.html"; PAGE = "watch-ad" })) {
    $file = Join-Path $Root $static.PATH
    if (-not (Test-Path -LiteralPath $file)) { throw "i18n: missing $($static.PATH) in $Root" }
    $text = [IO.File]::ReadAllText($file, $utf8)
    if ($text -notmatch "data-page=""$($static.PAGE)""") { throw "i18n: $($static.PATH) needs data-page=""$($static.PAGE)""" }
    $title = [regex]::Match($text, '<title>(?<t>[^<]*)</title>').Groups["t"].Value
    Collect-Meta $static.PAGE @{ PATH = $static.PATH; TITLE = $title }
    Collect-Strings $text $static.PATH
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

Build-I18n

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
