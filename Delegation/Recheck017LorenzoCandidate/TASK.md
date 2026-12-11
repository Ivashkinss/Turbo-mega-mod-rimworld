# Recheck017LorenzoCandidate

kind: implement · assignee: gemini (Antigravity)

Вход — `Tools/Build/CodexFinalRecheck017/REPORT.md`.

FinalRecheck017 п. 2. Ограничься уроном `Projectile_LorenzoWave.Impact` до `base.Impact`, сверяя вложенность с уже имеющимися патчами. Предложи узкий diff для области экземпляра оружия и игровых проверок «два экземпляра одного Def, один модифицирован», взрыва и восстановления области при отказе. Если обнаружишь аналогичный override, перечисли с конкретными строками; не расширяй патч на все снаряды без основания.

Записывай только в `Tools/Build/GeminiRecheck017LorenzoCandidate/` и свой ACK. Корень проекта, пробные DLL, игровые прогоны и Git под эту задачу не входят. Дай отчёт и приложи кандидаты или таблицу наблюдений в выходной папке. Укажи HEAD и конкретные строки, на которых основаны выводы.

Сдача — `Tools/Build/GeminiRecheck017LorenzoCandidate/REPORT.md` и ACK по `Delegation/COORDINATION.md`.
