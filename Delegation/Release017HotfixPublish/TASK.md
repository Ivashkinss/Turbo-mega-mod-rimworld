# Release017HotfixPublish

kind: run · assignee: claude

Вердикт ПРИНЯТЬ от Codex — Tools/Build/Release017Hotfix/RELEASE-ACCEPTED.md, хеши файлов — ACCEPTED-FILES.json рядом. Коммить ровно этот список. Запуск после ПРИНЯТЬ и завершения `Release017HotfixVerify`. Только из `Tools/Build/Release017Hotfix/Game/Mods/TurboMegaMod`, ветка `hotfix-0.17`. Сначала сопоставь SHA256 DLL, дерево производственных путей и версию с утверждённым результатом. Риличий main разработки и настройки игры пользователя не трогай.

Проверь `git -c http.sslBackend=openssl ls-remote --heads --tags origin main release v0.17`: основание main, родитель release и отсутствие v0.17 должны совпасть с проверенными. В случае расхождения верни отчёт. Не переписывай публичную историю. Codex уже сделал утверждённый коммит и создал локальную ветку release и тег. Точные SHA в Tools/Build/Release017Hotfix/LOCAL-RELEASE-REFS.json. Повторно коммитить или вызывать publish_release_branch.ps1 не нужно. Сверь HEAD, родителя origin/main, refs/heads/release, v0.17 и DLL перед push. Документация прогонов и перевод концов строк в обновлении VF в коммит не входят.

Опубликуй связанные refs одной операцией `git -c http.sslBackend=openssl push --atomic origin HEAD:refs/heads/main refs/heads/release:refs/heads/release refs/tags/v0.17:refs/tags/v0.17`. Это быстрый переход от текущих публичных refs и новый тег. Сверь удалённые SHA через ls-remote, архив release и версию; собери при необходимости локальный zip из того же release-коммита через git archive. Оставь точные SHA и URL. При сбое сети або доступа оставь принятый игровой пакет локально и запиши ошибку. Не выдавай локальную сборку за опубликованную.

Сдача — `Tools/Build/ClaudeRelease017HotfixPublish/REPORT.md` и ACK.
