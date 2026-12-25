# Карта проекта DiagramEditor

Этот справочник объясняет, где находятся исходники и как части редактора связаны между собой. Для запуска и работы с редактором см. [README.md](README.md).

**Разделы:** [Корень](#корень) · [UI](#ui) · [Application](#application) · [Domain](#domain) · [Infrastructure](#infrastructure) · [Tests](#tests) · [Пример прохождения команды](#как-работает-перетаскивание)

## С чего начать

- **Изменить вид окна** — откройте [MainWindow.axaml](src/DiagramEditor.UI/MainWindow.axaml). Меню и масштаб находятся сверху, инструменты и слои слева, инспектор справа.
- **Разобраться с мышью** — [CanvasControl.cs](src/DiagramEditor.UI/CanvasControl.cs) принимает события Avalonia, а [CanvasTools.cs](src/DiagramEditor.Application/Tools/CanvasTools.cs) решает, что делать при каждом жесте.
- **Понять, что хранится в проекте** — начните с [DiagramDocument.cs](src/DiagramEditor.Domain/Model/DiagramDocument.cs). В JSON попадают фигуры, группы, связи и настройки холста. Выделение, положение камеры и история отмены относятся к текущему сеансу.
- **Исправить отрисовку** — сетка и выделение находятся в [CanvasRenderer.cs](src/DiagramEditor.UI/CanvasRenderer.cs), сами фигуры на экране, в PNG и PDF — в [SkiaExportStrategies.cs](src/DiagramEditor.Infrastructure/Export/SkiaExportStrategies.cs). У SVG отдельная реализация.

## Корень

| Файл | За что отвечает |
| --- | --- |
| [DiagramEditor.sln](DiagramEditor.sln) | Решение для IDE и командной строки. Объединяет четыре проекта приложения и отдельный проект тестов. |
| [Directory.Build.props](Directory.Build.props) | Общие настройки компиляции: .NET 8, C# 12, проверка nullable-ссылок и неявные импорты. |
| [README.md](README.md) | Инструкция по запуску, созданию первой схемы, управлению, восстановлению и тестированию. |
| [PROJECT_MAP.md](PROJECT_MAP.md) | Этот справочник по исходным файлам. |
| [.gitignore](.gitignore) | Исключает из Git результаты сборки, локальные настройки IDE и временные файлы. |

В `src/` лежит приложение, в `tests/` — проверки. Папки `bin/` и `obj/` создаёт сборка: первая содержит готовые файлы, вторая — промежуточные и сгенерированные. Изменять исходники нужно вне этих папок.

**Зависимости проектов** (стрелка означает «ссылается на»):

```text
UI             → Infrastructure, Application, Domain
Infrastructure → Application, Domain
Application    → Domain
Domain         → нет ссылок на другие проекты решения
Tests          → UI, Infrastructure, Application, Domain
```

## UI

[Содержимое src/DiagramEditor.UI/](src/DiagramEditor.UI/) — запускаемый проект. Интерфейс построен по MVVM: разметка описывает элементы окна, а модели представления предоставляют им значения и команды.

| Файл | За что отвечает |
| --- | --- |
| [DiagramEditor.UI.csproj](src/DiagramEditor.UI/DiagramEditor.UI.csproj) | Задаёт тип приложения WinExe, включает компилируемые привязки и подключает Avalonia, FluentTheme и CommunityToolkit.Mvvm. |
| [Program.cs](src/DiagramEditor.UI/Program.cs) | Точка входа Main. Выбирает платформу Avalonia и запускает приложение. |
| [App.axaml](src/DiagramEditor.UI/App.axaml) | Общая тема Fluent и светлый режим независимо от темы системы. |
| [App.axaml.cs](src/DiagramEditor.UI/App.axaml.cs) | Загружает разметку приложения и создаёт главное окно. |
| [MainWindow.axaml](src/DiagramEditor.UI/MainWindow.axaml) | Разметка окна: меню, кнопки, палитра, список слоёв, холст, поля свойств, строка состояния и файловые сочетания клавиш. |
| [MainWindow.axaml.cs](src/DiagramEditor.UI/MainWindow.axaml.cs) | Связывает окно с моделью представления, передаёт фокус холсту, обрабатывает закрытие и запись последнего снимка. |
| [UnsavedDialog.cs](src/DiagramEditor.UI/UnsavedDialog.cs) | Окно подтверждения при попытке закрыть или заменить документ с несохранёнными изменениями. |
| [CanvasControl.cs](src/DiagramEditor.UI/CanvasControl.cs) | Адаптер ввода: захват указателя, мышь, колесо и клавиши. Рисует белую область, принимающую клики, и передаёт записанный кадр Skia в Avalonia. |
| [CanvasRenderer.cs](src/DiagramEditor.UI/CanvasRenderer.cs) | Применяет масштаб и смещение камеры, рисует сетку, вызывает рендерер документа и добавляет рамку выделения, маркеры, порты и направляющие. |
| [ViewModels/MainWindowViewModel.cs](src/DiagramEditor.UI/ViewModels/MainWindowViewModel.cs) | Выбор инструмента и слоя, команды правки, горячие клавиши объектов, масштаб и обновление интерфейса. Здесь же определена строка списка слоёв LayerRow. |
| [ViewModels/InspectorViewModel.cs](src/DiagramEditor.UI/ViewModels/InspectorViewModel.cs) | Заполняет поля свойств выбранного объекта, проверяет числа и HEX-цвета. Метод CreateCommand готовит изменения для кнопки «Применить». |
| [ViewModels/DocumentFiles.cs](src/DiagramEditor.UI/ViewModels/DocumentFiles.cs) | Вторая часть MainWindowViewModel (partial). Управляет файловыми диалогами, открытием, сохранением, экспортом, признаком несохранённых изменений и автосохранением. |

**Где искать обработчик кнопки.** Например, «Применить» привязана к `EditCommand` с параметром `apply`. CommunityToolkit.Mvvm генерирует команду по атрибуту `[RelayCommand]` над методом `Edit`. Аналогично `FileActionCommand` создаётся из `FileActionAsync`. Поэтому отдельных файлов с именами этих команд нет.

## Application

[Содержимое src/DiagramEditor.Application/](src/DiagramEditor.Application/) — действия редактора и алгоритмы, не зависящие от Avalonia.

| Файл | За что отвечает |
| --- | --- |
| [DiagramEditor.Application.csproj](src/DiagramEditor.Application/DiagramEditor.Application.csproj) | Подключает только Domain. |
| [Commands/CommandHistoryManager.cs](src/DiagramEditor.Application/Commands/CommandHistoryManager.cs) | Выполняет команды и ведёт два стека: отмены и повтора. Новая команда после отмены очищает стек повтора. |
| [Commands/EditorCommands.cs](src/DiagramEditor.Application/Commands/EditorCommands.cs) | Реализации Command, обход вложенных элементов и проверка блокировок. Состав команд приведён ниже. |
| [Tools/CanvasTools.cs](src/DiagramEditor.Application/Tools/CanvasTools.cs) | Конечный автомат ToolStateMachine, контракт ICanvasToolState и четыре состояния. Здесь же проверяется попадание в фигуры, стрелки и маркеры. |
| [Services/ShapeFactory.cs](src/DiagramEditor.Application/Services/ShapeFactory.cs) | Перечисление ShapeKind и фабрика фигур. Задаёт начальный радиус скругления и текст нового блока. |
| [Services/Viewport.cs](src/DiagramEditor.Application/Services/Viewport.cs) | Пересчитывает координаты между экраном и документом. Реализует сдвиг камеры и масштабирование относительно курсора. |
| [Services/SnappingService.cs](src/DiagramEditor.Application/Services/SnappingService.cs) | Привязка к шагу сетки и выравнивание по границам и центрам соседних фигур. Возвращает позицию и координаты направляющих. |
| [Services/ClipboardService.cs](src/DiagramEditor.Application/Services/ClipboardService.cs) | Внутренний буфер редактора. Копирует дерево с новыми идентификаторами, переносит связи между скопированными объектами и смещает вставку. |
| [Routing/RoutingStrategies.cs](src/DiagramEditor.Application/Routing/RoutingStrategies.cs) | Routes.For вычисляет путь по текущим портам. StraightRouting строит прямую, BezierRouting — кубическую кривую, OrthogonalRouting ищет ломаную вокруг препятствий. |

### Команды в EditorCommands.cs

| Действие | Классы |
| --- | --- |
| Создать фигуру или соединение | `AddShapeCommand`, `AddConnectorCommand` |
| Переместить или изменить размер | `MoveElementsCommand`, `ResizeElementCommand` |
| Изменить стиль, текст или стрелку | `ChangeStyleCommand`, `ChangeTextCommand`, `EditConnectorCommand` |
| Удалить объекты и связанные стрелки | `DeleteElementsCommand` |
| Собрать или разобрать группу | `GroupElementsCommand`, `UngroupElementsCommand` |
| Изменить порядок или блокировку | `ChangeZOrderCommand`, `ToggleLockCommand` |
| Изменить настройки холста | `ChangeCanvasSettingsCommand` |
| Объединить несколько правок в один шаг отмены | `BatchCommand` |

Базовый класс `LayerCommand` запоминает порядок элементов и связей перед структурными изменениями. Порядок в списке документа идёт от заднего плана к переднему. В панели слоёв он показан в обратном направлении.

### Состояния в CanvasTools.cs

- `SelectionState` — выбор щелчком или рамкой, перемещение и изменение размера за восемь маркеров.
- `CreateShapeState` — предварительный показ и создание фигуры щелчком или протягиванием.
- `ConnectState` — поиск портов, предварительная линия и создание связи.
- `PanState` — перемещение камеры. При временном панорамировании автомат запоминает предыдущий инструмент и возвращает его после отпускания кнопки.

## Domain

[Содержимое src/DiagramEditor.Domain/](src/DiagramEditor.Domain/) — данные схемы, геометрия и контракты. Здесь нет зависимостей от Avalonia и SkiaSharp.

| Файл | За что отвечает |
| --- | --- |
| [DiagramEditor.Domain.csproj](src/DiagramEditor.Domain/DiagramEditor.Domain.csproj) | Описание библиотеки доменной модели без внешних пакетов. |
| [Model/DiagramDocument.cs](src/DiagramEditor.Domain/Model/DiagramDocument.cs) | Корень документа: версия формата, настройки, элементы и соединения. Обходит дерево, находит координаты портов и передаёт объекты посетителю. |
| [Model/CanvasSettings.cs](src/DiagramEditor.Domain/Model/CanvasSettings.cs) | Видимость сетки, шаг, привязка и умные направляющие. |
| [Model/Connector.cs](src/DiagramEditor.Domain/Model/Connector.cs) | Соединение и его концы. PortRef хранит идентификатор элемента и сторону порта, а не координаты. Поэтому стрелку можно пересчитать после перемещения. |
| [Elements/DiagramElement.cs](src/DiagramEditor.Domain/Elements/DiagramElement.cs) | Общая основа фигур и групп: идентификатор, имя, блокировка, границы, четыре порта и трансформации. Атрибуты JsonDerivedType связывают типы с полем $type в JSON. |
| [Elements/Shapes.cs](src/DiagramEditor.Domain/Elements/Shapes.cs) | Базовый класс Shape и листья дерева: RectangleShape, EllipseShape, DiamondShape, TextBlockShape. Скругление — свойство CornerRadius прямоугольника. |
| [Elements/ShapeGroup.cs](src/DiagramEditor.Domain/Elements/ShapeGroup.cs) | Паттерн Composite. Группа вычисляет общие границы и делегирует перемещение, масштабирование, изменение стиля и обход своим дочерним элементам. |
| [Geometry/Point2D.cs](src/DiagramEditor.Domain/Geometry/Point2D.cs) | Точка или вектор: координаты, длина, сложение, вычитание и умножение на число. |
| [Geometry/Rect2D.cs](src/DiagramEditor.Domain/Geometry/Rect2D.cs) | Прямоугольная область: центр, границы, пересечение, объединение, перенос и пересчёт пропорций при масштабировании группы. |
| [Styles/Styles.cs](src/DiagramEditor.Domain/Styles/Styles.cs) | Цвета, шрифт, обводка, тип линии, варианты наконечников и маршрутизации. Формат цвета — 0xAARRGGBB. |
| [Contracts/IEditorCommand.cs](src/DiagramEditor.Domain/Contracts/IEditorCommand.cs) | Контракт команды: Execute применяет изменение, Undo отменяет. |
| [Contracts/IDiagramElementVisitor.cs](src/DiagramEditor.Domain/Contracts/IDiagramElementVisitor.cs) | Контракт Visitor: методы посещения фигур, связей, начала и конца группы. |
| [Contracts/IConnectorRoutingStrategy.cs](src/DiagramEditor.Domain/Contracts/IConnectorRoutingStrategy.cs) | Контракт построения маршрута и его типы данных: концы, путь, прямой сегмент LineTo и кривая CubicTo. |
| [Contracts/IExportStrategy.cs](src/DiagramEditor.Domain/Contracts/IExportStrategy.cs) | Перечисление ExportFormat и общий метод экспорта документа в поток. |

## Infrastructure

[Содержимое src/DiagramEditor.Infrastructure/](src/DiagramEditor.Infrastructure/) — преобразование документа в JSON, графику и файлы экспорта.

| Файл | За что отвечает |
| --- | --- |
| [DiagramEditor.Infrastructure.csproj](src/DiagramEditor.Infrastructure/DiagramEditor.Infrastructure.csproj) | Подключает Domain, Application, SkiaSharp и нативные библиотеки Skia для Linux. |
| [Persistence/JsonDocumentStore.cs](src/DiagramEditor.Infrastructure/Persistence/JsonDocumentStore.cs) | Контракт IDocumentStore и его реализация. Читает и записывает JSON через System.Text.Json, проверяет версию, стили, идентификаторы и ссылки на порты. |
| [Export/SceneVisitor.cs](src/DiagramEditor.Infrastructure/Export/SceneVisitor.cs) | Общая логика для Skia и SVG: обход типов фигур, маршруты и наконечники стрелок, границы экспорта и расчёт размера текста. |
| [Export/SkiaExportStrategies.cs](src/DiagramEditor.Infrastructure/Export/SkiaExportStrategies.cs) | SkiaRenderVisitor рисует фигуры, текст и линии на SKCanvas. PngExportStrategy кодирует изображение, PdfExportStrategy создаёт страницу PDF. |
| [Export/SvgExportStrategy.cs](src/DiagramEditor.Infrastructure/Export/SvgExportStrategy.cs) | SvgExportVisitor строит XML-элементы фигур, групп, текста и путей. SvgExportStrategy записывает итоговый SVG в поток. |

**Сохранение и экспорт — разные операции.** Файл и формат выбирает `DocumentFiles.cs`. Для редактируемой схемы он вызывает `JsonDocumentStore`, для изображения или PDF — соответствующую стратегию экспорта. Автосохранение использует тот же JSON-формат. В Windows снимок находится в `%LOCALAPPDATA%/DiagramEditor/session.json`.

## Tests

[Содержимое tests/DiagramEditor.Tests/](tests/DiagramEditor.Tests/) — автоматические проверки. Запуск из корня: `dotnet test tests/DiagramEditor.Tests`.

| Файл | За что отвечает |
| --- | --- |
| [DiagramEditor.Tests.csproj](tests/DiagramEditor.Tests/DiagramEditor.Tests.csproj) | Подключает проекты решения, xUnit, тестовый SDK и Avalonia Headless для проверки окна без рабочего стола. |
| [DomainAndApplicationTests.cs](tests/DiagramEditor.Tests/DomainAndApplicationTests.cs) | Базовые проверки истории, масштабирования группы, JSON, ортогональных сегментов и привязки к сетке. |
| [EditorTests.cs](tests/DiagramEditor.Tests/EditorTests.cs) | Сценарии редактирования: пересечения, жесты, отмена, группировка, блокировки, буфер обмена, обход препятствий и экспорт. |
| [WindowTests.cs](tests/DiagramEditor.Tests/WindowTests.cs) | Настройка тестового приложения и проверки окна: выбор инструмента, клик, применение свойств, цвета пикселей, отмена, автосохранение и восстановление. |

## Как работает перетаскивание

1. **Ввод.** `CanvasControl` получает нажатие мыши, захватывает указатель и передаёт экранную позицию в `ToolStateMachine`.
2. **Выбор.** `SelectionState` переводит позицию в координаты документа через `Viewport` и определяет, попал ли пользователь в фигуру, маркер или пустую область.
3. **Предпросмотр.** При движении мыши `SnappingService` уточняет позицию. Состояние отменяет предыдущий предварительный сдвиг и показывает новый, не заполняя историю на каждом движении.
4. **Фиксация.** При отпускании кнопки итоговый `MoveElementsCommand` попадает в `CommandHistoryManager`. Поэтому весь жест отменяется одним Ctrl+Z.
5. **Отрисовка.** `MainWindowViewModel.Refresh` обновляет панели и запрашивает перерисовку. `CanvasRenderer` вызывает `SkiaRenderVisitor`, а `Routes.For` заново вычисляет пути стрелок по новым положениям портов.
