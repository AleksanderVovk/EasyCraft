# Форматирование C#

Код игры и инструменты редактора в Assets/EasyCraft форматируются CSharpier 1.4.0.
Настройки находятся в .csharpierrc.json: отступ 4 пробела, ширина строки 100, CRLF.
.editorconfig задаёт те же отступы редактору.

Команды из корня F:/EasyCraft:

    dotnet tool restore
    dotnet csharpier format Assets/EasyCraft
    dotnet csharpier check Assets/EasyCraft

Версия инструмента закреплена в dotnet-tools.json. Сторонние пакеты и SDK форматировать не нужно.
Резервная копия исходных C#-файлов до первого форматирования находится в Backups/code-before-format-20261116-114512.zip.
