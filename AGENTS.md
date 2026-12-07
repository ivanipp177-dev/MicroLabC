# Правила для ИИ-агентов (QClaw и др.)

- Язык интерфейса и сообщений — русский. Код, имена — английский.
- Не менять `Directory.Build.props`, `Directory.Packages.props`, `global.json` без явной просьбы. Версии пакетов — только в `Directory.Packages.props`.
- Не трогать файлы ToupCamSDK (`toupcam.cs` подключается ссылкой).
- Новый функционал — новый проект `src/MicroLab.*` + тестовое приложение в `samples/` + тесты в `tests/`. Регистрация через `IMicroLabModule`.
- Библиотеки, кроме `MicroLab.Wpf` и `MicroLab.App`, не должны зависеть от WPF (target `net10.0`).
- События камеры приходят НЕ из UI-потока: в UI — только через `Dispatcher`.
- После изменений: `dotnet build` без ошибок и `dotnet test tests/MicroLab.Tests` — все тесты зелёные. Тесты пишутся на `SimulatedCamera`.
- Не удалять и не ослаблять существующие тесты ради прохождения сборки.
- Проверка без камеры: `dotnet run --project src/MicroLab.App -- --sim`.
