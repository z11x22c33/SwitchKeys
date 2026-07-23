$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$cache = Join-Path $root ".dictionary-cache"
$ruSource = Join-Path $cache "ru_50k.txt"
$enSource = Join-Path $cache "en_50k.txt"
$ruOutput = Join-Path $root "dictionary-ru.txt"
$enOutput = Join-Path $root "dictionary-en.txt"

New-Item -ItemType Directory -Force -Path $cache | Out-Null
if (-not (Test-Path -LiteralPath $ruSource)) {
    Invoke-WebRequest -UseBasicParsing `
        -Uri "https://raw.githubusercontent.com/hermitdave/FrequencyWords/master/content/2018/ru/ru_50k.txt" `
        -OutFile $ruSource
}
if (-not (Test-Path -LiteralPath $enSource)) {
    Invoke-WebRequest -UseBasicParsing `
        -Uri "https://raw.githubusercontent.com/hermitdave/FrequencyWords/master/content/2018/en/en_50k.txt" `
        -OutFile $enSource
}

function Read-ExistingWords([string]$path) {
    if (-not (Test-Path -LiteralPath $path)) { return @() }
    return @(Get-Content -Encoding UTF8 -LiteralPath $path |
        ForEach-Object { $_.Trim().ToLowerInvariant() } |
        Where-Object { $_ -and -not $_.StartsWith("#") })
}

function Read-FrequencyWords([string]$path, [string]$pattern, [int]$limit) {
    $words = New-Object System.Collections.Generic.List[string]
    foreach ($line in Get-Content -Encoding UTF8 -LiteralPath $path) {
        $word = ($line -split "\s+", 2)[0].Trim().ToLowerInvariant()
        if ($word.Length -ge 3 -and $word -cmatch $pattern) {
            $words.Add($word)
            if ($words.Count -ge $limit) { break }
        }
    }
    return $words
}

function Merge-Unique([object[]]$groups) {
    $seen = New-Object "System.Collections.Generic.HashSet[string]" ([System.StringComparer]::OrdinalIgnoreCase)
    $result = New-Object System.Collections.Generic.List[string]
    foreach ($group in $groups) {
        foreach ($word in $group) {
            $normalized = ([string]$word).Trim().ToLowerInvariant()
            if ($normalized -and $seen.Add($normalized)) { $result.Add($normalized) }
        }
    }
    return $result
}

$ruSlangAndTech = @(
    "админ", "админы", "админка", "айтишник", "айтишники", "апдейт", "апдейтить",
    "баг", "баги", "багфикс", "бэкап", "бэкапы", "браузер", "браузеры", "бэкенд",
    "бекенд", "фронтенд", "фронт", "фреймворк", "библиотека", "код", "кодить",
    "коммит", "коммиты", "репозиторий", "репа", "ветка", "пулл", "пуш", "пушить",
    "мердж", "мерджить", "релиз", "релизы", "деплой", "деплоить", "прод", "продакшен",
    "дев", "девопс", "сервер", "сервак", "клиент", "база", "базы", "датабаза", "бд",
    "запрос", "апи", "токен", "ключ", "лог", "логи", "дебаг", "дебажить", "тесты",
    "юнит", "интеграция", "сборка", "билд", "билдить", "пайплайн", "контейнер",
    "докер", "кубер", "кластер", "облако", "хост", "домен", "порт", "сокет", "поток",
    "процесс", "тред", "память", "кеш", "кэш", "куки", "сессия", "авторизация",
    "аутентификация", "интерфейс", "фича", "таск", "тикет", "спринт", "стендап",
    "дедлайн", "митинг", "созвон", "скрин", "скриншот", "конфиг", "настройка",
    "переменная", "зависимость", "пакет", "модуль", "плагин", "драйвер", "винда",
    "линукс", "макось", "андроид", "айос", "гит", "гитхаб", "гитлаб", "джира",
    "слак", "телега", "чат", "бот", "нейросеть", "промпт", "модель", "агент",
    "эмбеддинг", "датасет", "инференс", "рантайм", "компилятор", "бинарник",
    "исходник", "скрипт", "терминал", "консоль", "команда", "функция", "метод",
    "класс", "объект", "массив", "строка", "булево", "исключение", "ошибка",
    "предупреждение", "эндпоинт", "протокол", "сокеты", "микросервис",
    "ок", "окей", "норм", "нормас", "круто", "супер", "классно", "кайф", "лол",
    "кек", "рофл", "жиза", "кринж", "имба", "топ", "топчик", "мем", "мемы",
    "вайб", "хейт", "хейтер", "флекс", "фейл", "сорри", "плиз", "спс", "пасиб",
    "прив", "здарова", "здрасьте", "чел", "бро", "чувак", "народ", "ребята",
    "девчонки", "пацаны", "го", "погнали", "изи", "хард", "рандом", "пруф",
    "фейк", "лайк", "дизлайк", "репост", "пост", "сторис", "стрим", "стример",
    "донат", "бан", "мут", "флуд", "спам", "оффтоп", "аккаунт", "акк", "ава", "личка"
)

$enSlangAndTech = @(
    "api", "backend", "frontend", "framework", "library", "code", "coding", "commit",
    "repository", "repo", "branch", "pull", "push", "merge", "release", "deploy",
    "deployment", "production", "staging", "server", "client", "database", "query",
    "token", "key", "log", "logs", "debug", "testing", "tests", "unit", "integration",
    "build", "pipeline", "container", "docker", "kubernetes", "cluster", "cloud",
    "host", "domain", "port", "socket", "thread", "memory", "cache", "cookie",
    "session", "authorization", "authentication", "interface", "feature", "task",
    "ticket", "sprint", "standup", "deadline", "meeting", "call", "screenshot",
    "config", "configuration", "environment", "dependency", "package", "module",
    "plugin", "driver", "windows", "linux", "macos", "android", "ios", "git",
    "github", "gitlab", "jira", "slack", "telegram", "chat", "bot", "neural",
    "network", "prompt", "model", "agent", "embedding", "dataset", "inference",
    "runtime", "compiler", "binary", "source", "script", "shell", "terminal",
    "console", "command", "function", "method", "class", "object", "variable",
    "array", "string", "integer", "boolean", "exception", "error", "warning",
    "request", "response", "endpoint", "protocol", "http", "https", "websocket",
    "json", "xml", "yaml", "sql", "nosql", "redis", "postgres", "mysql", "nginx",
    "apache", "react", "angular", "vue", "node", "python", "java", "kotlin",
    "swift", "rust", "golang", "dotnet", "csharp", "cpp", "javascript",
    "typescript", "html", "css", "microservice", "localhost", "serverless",
    "lol", "lmao", "rofl", "btw", "imo", "imho", "idk", "tbh", "afaik", "asap",
    "brb", "omg", "wtf", "gg", "ez", "nope", "yep", "yeah", "gonna", "wanna",
    "gotta", "kinda", "sorta", "dude", "bro", "buddy", "cool", "awesome", "nice",
    "cringe", "vibe", "vibes", "meme", "memes", "based", "flex", "fail", "fake",
    "random", "proof", "like", "repost", "stream", "streamer", "donate", "ban",
    "mute", "flood", "spam", "offtopic", "account", "avatar", "dm", "pm"
)

$ruExisting = Read-ExistingWords $ruOutput
$enExisting = Read-ExistingWords $enOutput
$ruFrequency = Read-FrequencyWords $ruSource "^[а-яё]+$" 6000
$enFrequency = Read-FrequencyWords $enSource "^[a-z]+$" 6000
$ruWords = Merge-Unique @($ruExisting, $ruFrequency, $ruSlangAndTech)
$enWords = Merge-Unique @($enExisting, $enFrequency, $enSlangAndTech)

$utf8Bom = New-Object System.Text.UTF8Encoding($true)
$ruHeader = @(
    "# Русский словарь AutoLayout. Одно слово на строку.",
    "# Частотная основа: hermitdave/FrequencyWords, OpenSubtitles 2018, CC BY-SA 4.0.",
    "# Дополнен разговорной и IT-лексикой.",
    ""
)
$enHeader = @(
    "# English AutoLayout dictionary. One word per line.",
    "# Frequency base: hermitdave/FrequencyWords, OpenSubtitles 2018, CC BY-SA 4.0.",
    "# Extended with conversational slang and IT vocabulary.",
    ""
)

[System.IO.File]::WriteAllLines($ruOutput, @($ruHeader + $ruWords), $utf8Bom)
[System.IO.File]::WriteAllLines($enOutput, @($enHeader + $enWords), $utf8Bom)
Write-Output ("Dictionaries updated: RU={0}, EN={1}" -f $ruWords.Count, $enWords.Count)
