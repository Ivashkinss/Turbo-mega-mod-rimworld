# Release018PlayerFilesAudit

kind: implement · assignee: gemini

Проверь состав архива `Tools/Build/CodexRelease018DraftArtifacts/Turbo-mega-mod-0.18-RC-03E751B1.zip` по отдельному дереву `Tools/Build/CodexRelease018Draft`. Сверь пути, которые загружает `LoadFolders.xml`, наличие DLL и ресурсов, версию и packageId в About.xml. Проверь, что в ZIP нет логов, сейвов, настроек пользователя, проб и инструментов разработки. Отдельно посмотри, какие ограничения установщика могут проявиться при распаковке под Windows, и приведи точные пути для любой проблемы. Укажи SHA256 архива и DLL, методы проверки и конкретные несовпадения.

Игра и сборка DLL уже заняты прогонами Codex. Эта задача выполняется чтением файлов, без запуска игры, сборки, записи в черновик, изменения Git или публикации. Запись только в `Tools/Build/GeminiRelease018PlayerFilesAudit/` и собственный ACK.

Сдача — `Tools/Build/GeminiRelease018PlayerFilesAudit/REPORT.md` и ACK по `Delegation/COORDINATION.md`.
