# SDVGlauncher Preview

Публичное превью интерфейса SDVGlauncher для Windows x64. Это не готовый игровой лаунчер: в опубликованной сборке вход Microsoft и запуск Minecraft не настроены.

[Скачать Windows-превью (Releases)](../../releases) · [Инструкция](PREVIEW.md)

В проекте есть движок .NET, оболочка Electron, готовый веб-бандл интерфейса и скрипты сборки. Игровые файлы, чужие ключи, настройки и миры игроков в репозиторий не входят. SDVGlauncher не связан с Microsoft или Mojang.

## Сборка

На Windows с .NET SDK 10 и Node.js открой PowerShell в папке проекта и выполни:

    powershell -NoProfile -File .\scripts\build.ps1

Готовый ZIP появится в папке `out`. См. `THIRD-PARTY-NOTICES.txt` для лицензий сторонних компонентов.
