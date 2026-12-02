# История изменений

Все значимые изменения проекта фиксируются в этом файле.
Формат основан на [Keep a Changelog](https://keepachangelog.com/ru/1.1.0/),
версии следуют [Semantic Versioning](https://semver.org/lang/ru/).

## [1.2.0] — 2026-12-02

### Added

- Проверка обновлений: автоматическая при запуске (можно отключить) и ручная из меню трея, с переходом на страницу GitHub Release.
- Глобальные горячие клавиши (играть/пауза, стоп, громче/тише, показать панель) с настройкой комбинаций; локальные горячие клавиши в панели и управление громкостью колесом мыши.
- Установщик Windows (Inno Setup) собирается в CI и публикуется в Release вместе с ZIP; `build.ps1` получил флаг `-Installer`.
- Индикатор состояния в иконке трея (играет/пауза/загрузка/ошибка).

### Fixed

- При неожиданном завершении mpv во время активного воспроизведения выполняется автоматический перезапуск и переподключение к потоку.
- Кодировка `build.ps1` стабилизирована (UTF-8 BOM) для надёжного запуска в Windows PowerShell 5.1.
## [1.1.2] — 2026-12-01

### Added

- `CHANGELOG.md` с историей версий; файл включается в готовый ZIP-архив.
- Ссылка на историю изменений в `README.md` и `README.txt`.

## [1.1.1] — 2026-12-01

### Added

- `LICENSE` — MIT-лицензия на исходный код проекта; файл включается в архив.
- Раздел «Лицензия» в `README.md` и `README.txt`.

### Changed

- `THIRD_PARTY_NOTICES.md` уточняет, что MIT не распространяется на сторонние
  бинарники (`mpv.exe`, `d3dcompiler_43.dll`).
- Версия сборки обновлена до `1.1.1.0`.

## [1.1.0] — 2026-12-01

### Added

- GitHub Actions (`build-release.yml`): сборка при push, артефакт и публикация
  ZIP-архива в Release по тегу `v*`.
- `tools/fetch-deps.ps1` — загрузка официальных `mpv.exe` и `LICENSE.GPL`,
  извлечение `d3dcompiler_43.dll` из DirectX End-User Runtime (June 2010).
- `THIRD_PARTY_NOTICES.md` — сведения о сторонних компонентах.
- Миграция настроек из `%APPDATA%\Radio++` в `%APPDATA%\RadioTray-Win11` и
  замена старой записи автозапуска `RadioPlusPlus`.
- `AppInfo.cs` — единые имена приложения в коде.

### Changed

- Приложение и исполняемый файл переименованы в `RadioTray-Win11` /
  `RadioTray-Win11.exe`; namespace стал `RadioTrayWin11`.
- Новые имя, иконка, mutex'ы, IPC-канал и user agent; упоминания оригинального
  Radio++ оставлены только в описании порта и благодарностях.
- `build.ps1` получил параметры `-OutputDir` и `-Version`; в архив добавились
  `LICENSE.GPL` и `THIRD_PARTY_NOTICES.md`.
- Версия сборки обновлена до `1.1.0.0`.

## [1.0.0] — 2026-12-01

### Added

- Первый импорт исходников порта radio++ для Windows 11: трей-апплет, панель
  воспроизведения, настройки, поиск станций через Radio Browser, скачивание
  песен через yt-dlp и сборка через `build.ps1`.
- `README.md`, `README.txt`, `app.manifest`, `.gitignore`.
- Публичный репозиторий `victor1810/RadioTray-Win11`.

[1.2.0]: https://github.com/victor1810/RadioTray-Win11/compare/v1.1.2...v1.2.0
[1.1.2]: https://github.com/victor1810/RadioTray-Win11/compare/v1.1.1...v1.1.2
[1.1.1]: https://github.com/victor1810/RadioTray-Win11/compare/v1.1.0...v1.1.1
[1.1.0]: https://github.com/victor1810/RadioTray-Win11/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/victor1810/RadioTray-Win11/releases/tag/v1.0.0
