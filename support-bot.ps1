# LLMCompanion support bot poller — polls Telegram getUpdates + replies.
# Feedback is logged to support-inbox.jsonl so the dev can review + fix.
$ErrorActionPreference = 'Continue'
$token   = "8286697172:AAE22_eiNoWheGrpDVTsl79mJ8j7GpozWoU"
$base    = "https://api.telegram.org/bot$token"
$repo    = "IharShyrynkou/llmcompanion"
$inbox   = "C:\LLMCompanion\support-inbox.jsonl"
$logFile = "C:\LLMCompanion\support-bot.log"
$offset  = 0

function Log($m) { "$(Get-Date -Format o) $m" | Add-Content $logFile }

function Send-Telegram($chatId, $text) {
    $body = @{ chat_id = $chatId; text = $text; parse_mode = "Markdown" } | ConvertTo-Json -Depth 4
    try {
        Invoke-RestMethod "$base/sendMessage" -Method Post -ContentType "application/json" -Body $body | Out-Null
        Log "sent to $chatId"
    } catch { Log "send failed: $($_.Exception.Message)" }
}

function Get-LatestRelease {
    # Try gh (authenticated, works for private repos) first, then the plain API.
    try {
        $r = gh api "repos/$repo/releases/latest" 2>$null | ConvertFrom-Json
        if ($r) {
            $apk = $r.assets | Where-Object { $_.name -match '\.apk$' } | Select-Object -First 1
            $apkUrl = if ($apk) { $apk.browser_download_url } else { $r.html_url }
            return @{ Version = $r.tag_name; Page = $r.html_url; Apk = $apkUrl }
        }
    } catch { Log "gh release failed: $($_.Exception.Message)" }
    try {
        $r = Invoke-RestMethod "https://api.github.com/repos/$repo/releases/latest" -TimeoutSec 15
        $apk = $r.assets | Where-Object { $_.name -match '\.apk$' } | Select-Object -First 1
        $apkUrl = if ($apk) { $apk.browser_download_url } else { $r.html_url }
        return @{ Version = $r.tag_name; Page = $r.html_url; Apk = $apkUrl }
    } catch { Log "api release failed: $($_.Exception.Message)"; return $null }
}

function Handle($u) {
    $msg = $u.message; if (-not $msg) { return }
    $chatId = $msg.chat.id
    $text = ""; if ($msg.text) { $text = $msg.text.Trim() }
    if (-not $text) { return }
    $lower = $text.ToLower()

    @{ ts = (Get-Date).ToString("o"); chat_id = $chatId; from = $msg.from.username; text = $text } |
        ConvertTo-Json -Compress | Add-Content $inbox

    if     ($lower -match '^/start')    { Send-Telegram $chatId "👋 Привет! Я бот техподдержки *LLMCompanion*.`nКидай баги, замечания и пожелания — я их зафиксирую и передам разработчику.`n`nКоманды: /bug · /wish · /feedback · /apk · /help" }
    elseif ($lower -match '^/help')     { Send-Telegram $chatId "🤖 *Команды:*`n/bug — сообщить о баге`n/wish — пожелание или идея`n/feedback — отзыв`n/apk — актуальная версия APK`n/help — эта справка`n`Или просто напиши сообщение — я его запишу." }
    elseif ($lower -match '^/(apk|release|version)') {
        $rel = Get-LatestRelease
        if ($rel) { Send-Telegram $chatId "📦 *Актуальная версия APK*`nВерсия: ``$($rel.Version)```nСтраница релиза: $($rel.Page)`nAPK: $($rel.Apk)" }
        else      { Send-Telegram $chatId "⚠️ Пока не удалось получить релизы. Попробуй позже или смотри $repo на GitHub." }
    }
    elseif ($lower -match '^/bug')      { Send-Telegram $chatId "🐞 Баг принят! Спасибо — поправлю. 🔧" }
    elseif ($lower -match '^/wish')     { Send-Telegram $chatId "✨ Пожелание принято! Записал." }
    elseif ($lower -match '^/feedback') { Send-Telegram $chatId "📨 Отзыв принят! Спасибо за обратную связь." }
    else                                { Send-Telegram $chatId "📨 Принял! Записал твоё сообщение — разработчик посмотрит и поправит." }
}

Log "poller started"
while ($true) {
    try {
        $r = Invoke-RestMethod "$base/getUpdates?timeout=10&offset=$offset" -TimeoutSec 25
        foreach ($u in $r.result) { $offset = $u.update_id + 1; Handle $u }
    } catch {
        Log "poll error: $($_.Exception.Message)"
        Start-Sleep -Seconds 5
    }
    Start-Sleep -Seconds 1
}