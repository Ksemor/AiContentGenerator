using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using AiContentGenerator.Core.Domain.Enums;
using AiContentGenerator.Core.Domain.Models;
using AiContentGenerator.Core.Domain.Templates;
using AiContentGenerator.Core.Services.AI;
using AiContentGenerator.Core.Services.Export;
using AiContentGenerator.Core.Services.Factories;
using AiContentGenerator.Core.Services.Storage;
using AiContentGenerator.Core.Services.Utils;

namespace AiContentGenerator.WinForms.UI;

// Главное окно приложения. Вёрстка полностью программная, без .Designer.cs и .resx.
// Слой UI не содержит HTTP-запросов и сборки промптов — только работа через интерфейсы Core.
public sealed class MainForm : Form
{
    private readonly ISettingsStorage _settingsStorage;
    private readonly IHistoryStorage _historyStorage;
    private readonly IAiService _openAiService;
    private readonly IAiService _mockAiService;
    private readonly IReadOnlyList<IContentExporter> _exporters;

    private AppSettings _settings;
    private readonly List<GenerationRecord> _history = new();
    private bool _isGenerating;

    // Отмена текущей генерации: токен прокидывается в IAiService.GenerateTextAsync.
    private CancellationTokenSource? _generationCts;

    // Последняя запись генерации: из нее берутся корректные метаданные для экспорта.
    private GenerationRecord? _lastRecord;

    // Верхняя панель
    private ToolStrip _toolStrip = null!;
    private ToolStripButton _settingsButton = null!;
    private ToolStripLabel _modeLabel = null!;

    // Левая колонка — параметры генерации
    private TableLayoutPanel _paramsLayout = null!;
    private ComboBox _templateCombo = null!;
    private TextBox _topicBox = null!;
    private ComboBox _toneCombo = null!;
    private TrackBar _wordCountBar = null!;
    private Label _wordCountLabel = null!;
    private ComboBox _languageCombo = null!;
    private TrackBar _temperatureBar = null!;
    private Label _temperatureLabel = null!;
    private Panel _dynamicPanel = null!;
    private Button _generateButton = null!;
    private ProgressBar _progressBar = null!;

    // Динамические контролы специфичных полей шаблона
    private TextBox? _articleKeywords;
    private NumericUpDown? _articleSections;
    private CheckBox? _articleConclusion;
    private TextBox? _socialPlatform;
    private CheckBox? _socialHashtags;
    private CheckBox? _socialEmoji;
    private TextBox? _emailRecipient;
    private TextBox? _emailPurpose;
    private TextBox? _emailCta;
    private TextBox? _transformSource;
    private TextBox? _transformGoal;

    // Правая колонка
    private TabControl _tabs = null!;
    private TabPage _editorTab = null!;
    private TabPage _historyTab = null!;
    private TextBox _editorBox = null!;
    private Label _statsLabel = null!;
    private FlowLayoutPanel _editorButtons = null!;
    private TextBox _historySearchBox = null!;
    private DataGridView _historyGrid = null!;
    private SplitContainer _contentSplit = null!;

    // Нижняя полоса
    private StatusStrip _statusStrip = null!;
    private ToolStripStatusLabel _statusLabel = null!;

    private int _paramRow;

    public MainForm(
        ISettingsStorage settingsStorage,
        IHistoryStorage historyStorage,
        IAiService openAiService,
        IAiService mockAiService,
        IReadOnlyList<IContentExporter> exporters,
        AppSettings settings)
    {
        _settingsStorage = settingsStorage ?? throw new ArgumentNullException(nameof(settingsStorage));
        _historyStorage = historyStorage ?? throw new ArgumentNullException(nameof(historyStorage));
        _openAiService = openAiService ?? throw new ArgumentNullException(nameof(openAiService));
        _mockAiService = mockAiService ?? throw new ArgumentNullException(nameof(mockAiService));
        _exporters = exporters ?? throw new ArgumentNullException(nameof(exporters));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));

        BuildLayout();
        ApplyUiFont();
        WireEvents();
        UpdateDynamicPanel();
        RefreshModeIndicator();
        UpdateStatistics();
    }

    // Активный сервис выбирается по текущим настройкам (Mock или реальный).
    private IAiService ActiveService => _settings.UseMockService ? _mockAiService : _openAiService;

    private TemplateType SelectedTemplateType =>
        ((EnumOption<TemplateType>)_templateCombo.SelectedItem!).Value;

    private ToneOfVoice SelectedTone =>
        ((EnumOption<ToneOfVoice>)_toneCombo.SelectedItem!).Value;

    private int SelectedWordCount => _wordCountBar.Value * ContentTemplate.WordCountStep;

    // Язык выбирается только из справочника ядра: свободный ввод отклоняется валидацией шаблона.
    private string SelectedLanguage =>
        _languageCombo.SelectedItem?.ToString() ?? SupportedLanguages.Default;

    private double SelectedTemperature => _temperatureBar.Value / 10.0;

    // ---------------------------------------------------------------------
    // Построение интерфейса
    // ---------------------------------------------------------------------

    private void BuildLayout()
    {
        Text = "Генератор контента с ИИ";
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1060, 720);
        MinimumSize = new Size(900, 620);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // ToolStrip
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));  // контент
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // StatusStrip

        root.Controls.Add(BuildToolStrip(), 0, 0);
        root.Controls.Add(BuildContentSplit(), 0, 1);
        root.Controls.Add(BuildStatusStrip(), 0, 2);

        Controls.Add(root);
    }

    private ToolStrip BuildToolStrip()
    {
        _toolStrip = new ToolStrip { Dock = DockStyle.Fill, GripStyle = ToolStripGripStyle.Hidden };

        _settingsButton = new ToolStripButton("Настройки подключения");
        _settingsButton.Click += OnSettingsClick;

        _modeLabel = new ToolStripLabel { Text = "Режим: не настроен", ForeColor = Color.DimGray };

        _toolStrip.Items.Add(_settingsButton);
        _toolStrip.Items.Add(new ToolStripSeparator());
        _toolStrip.Items.Add(_modeLabel);
        return _toolStrip;
    }

    private StatusStrip BuildStatusStrip()
    {
        _statusStrip = new StatusStrip { Dock = DockStyle.Fill };
        _statusLabel = new ToolStripStatusLabel
        {
            Text = "Готово.",
            Spring = true,
            TextAlign = ContentAlignment.MiddleLeft
        };
        _statusStrip.Items.Add(_statusLabel);
        return _statusStrip;
    }

    private const int Panel1MinWidth = 300;
    private const int Panel2MinWidth = 380;
    private const int DefaultLeftColumnWidth = 360;

    private SplitContainer BuildContentSplit()
    {
        // Panel1MinSize, Panel2MinSize и SplitterDistance выставляются в OnShown/FitSplitter:
        // в конструкторе у SplitContainer ширина по умолчанию 150px, и установка минимумов
        // 300/380 сразу падает с InvalidOperationException.
        _contentSplit = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Vertical,
            FixedPanel = FixedPanel.Panel1,
            SplitterWidth = 6
        };
        _contentSplit.Panel1.Controls.Add(BuildParamsPanel());
        _contentSplit.Panel2.Controls.Add(BuildTabs());
        return _contentSplit;
    }

    // Окно уже разложено и имеет реальную ширину — задаем удобную ширину левой колонки.
    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        FitSplitter(preferredDistance: DefaultLeftColumnWidth);
    }

    // При растягивании окна сплиттер не выталкивает панели за минимальную ширину.
    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        FitSplitter();
    }

    private void FitSplitter(int? preferredDistance = null)
    {
        if (_contentSplit is null || _contentSplit.IsDisposed || !_contentSplit.IsHandleCreated
            || WindowState == FormWindowState.Minimized)
        {
            return;
        }

        var maxDistance = _contentSplit.Width - Panel2MinWidth - _contentSplit.SplitterWidth;
        if (maxDistance < Panel1MinWidth)
        {
            return;
        }

        var target = Math.Clamp(
            preferredDistance ?? _contentSplit.SplitterDistance,
            Panel1MinWidth,
            maxDistance);

        if (_contentSplit.SplitterDistance != target)
        {
            _contentSplit.SplitterDistance = target;
        }

        if (_contentSplit.Panel1MinSize != Panel1MinWidth)
        {
            _contentSplit.Panel1MinSize = Panel1MinWidth;
        }

        if (_contentSplit.Panel2MinSize != Panel2MinWidth)
        {
            _contentSplit.Panel2MinSize = Panel2MinWidth;
        }
    }

    private Control BuildParamsPanel()
    {
        var host = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(8) };

        _paramsLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 1,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink
        };
        _paramsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _paramRow = 0;

        _templateCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        _templateCombo.Items.Add(new EnumOption<TemplateType>(TemplateType.Article, "Статья в блог"));
        _templateCombo.Items.Add(new EnumOption<TemplateType>(TemplateType.SocialPost, "Пост для соцсетей"));
        _templateCombo.Items.Add(new EnumOption<TemplateType>(TemplateType.Email, "Деловое письмо"));
        _templateCombo.Items.Add(new EnumOption<TemplateType>(TemplateType.TextTransform, "Рерайт / Обработка текста"));
        _templateCombo.SelectedIndex = 0;

        _topicBox = new TextBox { MaxLength = ContentTemplate.MaxTopicLength };

        _toneCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        _toneCombo.Items.Add(new EnumOption<ToneOfVoice>(ToneOfVoice.Official, "Официальный"));
        _toneCombo.Items.Add(new EnumOption<ToneOfVoice>(ToneOfVoice.Friendly, "Дружелюбный"));
        _toneCombo.Items.Add(new EnumOption<ToneOfVoice>(ToneOfVoice.Expert, "Экспертный"));
        _toneCombo.Items.Add(new EnumOption<ToneOfVoice>(ToneOfVoice.Sales, "Продающий"));
        _toneCombo.Items.Add(new EnumOption<ToneOfVoice>(ToneOfVoice.Humorous, "С юмором"));
        _toneCombo.SelectedIndex = 1;

        _wordCountBar = new TrackBar
        {
            AutoSize = false,
            Height = 26,
            Minimum = ContentTemplate.MinWordCount / ContentTemplate.WordCountStep,
            Maximum = ContentTemplate.MaxWordCount / ContentTemplate.WordCountStep,
            TickFrequency = 1,
            Value = ContentTemplate.DefaultWordCount / ContentTemplate.WordCountStep,
            SmallChange = 1,
            LargeChange = 2
        };
        _wordCountLabel = MakeCaption($"Объем: ~{ContentTemplate.DefaultWordCount} слов");

        _languageCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        foreach (var language in SupportedLanguages.All)
        {
            _languageCombo.Items.Add(language);
        }
        _languageCombo.SelectedItem = SupportedLanguages.Default;

        _temperatureBar = new TrackBar
        {
            AutoSize = false,
            Height = 26,
            Minimum = 0,
            Maximum = 10,
            TickFrequency = 1,
            Value = 7,
            SmallChange = 1,
            LargeChange = 1
        };
        _temperatureLabel = MakeCaption("Температура: 0.7");

        // Контейнер панелей шаблонов: панели создаются один раз и переключаются видимостью.
        _dynamicPanel = new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink
        };

        _generateButton = new Button
        {
            Text = "Сгенерировать",
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MinimumSize = new Size(0, 38),
            Padding = new Padding(8, 4, 8, 4)
        };
        _progressBar = new ProgressBar
        {
            Style = ProgressBarStyle.Marquee,
            MarqueeAnimationSpeed = 30,
            Height = 12,
            Visible = false
        };

        AddParamControl("Шаблон:", _templateCombo);
        AddParamControl("Тема:", _topicBox);
        AddParamControl("Тональность:", _toneCombo);
        AddParamControl("Язык:", _languageCombo);
        AddParamControl(_wordCountLabel, _wordCountBar);
        AddParamControl(_temperatureLabel, _temperatureBar);
        AddParamControl("Параметры шаблона:", _dynamicPanel);
        AddParamControl(string.Empty, _generateButton);
        AddParamControl(string.Empty, _progressBar);

        host.Controls.Add(_paramsLayout);
        return host;
    }

    private TabControl BuildTabs()
    {
        _tabs = new TabControl { Dock = DockStyle.Fill };
        _editorTab = new TabPage("Редактор");
        _historyTab = new TabPage("История");
        _editorTab.Controls.Add(BuildEditorTab());
        _historyTab.Controls.Add(BuildHistoryTab());
        _tabs.TabPages.Add(_editorTab);
        _tabs.TabPages.Add(_historyTab);
        return _tabs;
    }

    private Control BuildEditorTab()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(8)
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        _editorBox = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            Font = UiFont.CreateEditor(),
            WordWrap = true
        };

        _statsLabel = new Label
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ForeColor = Color.DimGray,
            Padding = new Padding(0, 6, 0, 6),
            Text = "Символов: 0 | Без пробелов: 0 | Слов: 0"
        };

        _editorButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true
        };

        var copyButton = new Button { Text = "Копировать", AutoSize = true, Margin = new Padding(0, 0, 6, 0) };
        copyButton.Click += OnCopyClick;
        _editorButtons.Controls.Add(copyButton);

        // Динамическая генерация кнопок экспорта в цикле по стратегиям.
        foreach (var exporter in _exporters)
        {
            var exporterRef = exporter;
            var button = new Button
            {
                Text = $"Экспорт: {exporterRef.Description}",
                AutoSize = true,
                Margin = new Padding(0, 0, 6, 0)
            };
            button.Click += async (_, _) => await ExportAsync(exporterRef);
            _editorButtons.Controls.Add(button);
        }

        layout.Controls.Add(_editorBox, 0, 0);
        layout.Controls.Add(_statsLabel, 0, 1);
        layout.Controls.Add(_editorButtons, 0, 2);
        return layout;
    }

    private Control BuildHistoryTab()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(8)
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var searchBar = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Margin = new Padding(0, 0, 0, 8)
        };
        searchBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        searchBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        searchBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _historySearchBox = new TextBox
        {
            Dock = DockStyle.Fill,
            PlaceholderText = "Поиск по теме, шаблону, тону или тексту...",
            Margin = new Padding(6, 2, 6, 0)
        };
        var clearSearchButton = new Button
        {
            Text = "Сброс",
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Margin = new Padding(0)
        };
        clearSearchButton.Click += (_, _) => _historySearchBox.Clear();

        searchBar.Controls.Add(MakeCaption("Поиск:"), 0, 0);
        searchBar.Controls.Add(_historySearchBox, 1, 0);
        searchBar.Controls.Add(clearSearchButton, 2, 0);

        _historyGrid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            AutoGenerateColumns = false,
            RowHeadersVisible = false,
            MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            BackgroundColor = SystemColors.Window
        };
        _historyGrid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Дата", Width = 140, SortMode = DataGridViewColumnSortMode.NotSortable
        });
        _historyGrid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Шаблон", Width = 170, SortMode = DataGridViewColumnSortMode.NotSortable
        });
        _historyGrid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Тема", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
            SortMode = DataGridViewColumnSortMode.NotSortable
        });
        _historyGrid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Тон", Width = 130, SortMode = DataGridViewColumnSortMode.NotSortable
        });

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            Margin = new Padding(0, 8, 0, 0)
        };

        var openButton = new Button { Text = "Открыть в редакторе", AutoSize = true, Margin = new Padding(0, 0, 6, 0) };
        openButton.Click += OnOpenInEditorClick;
        var deleteButton = new Button { Text = "Удалить", AutoSize = true, Margin = new Padding(0, 0, 6, 0) };
        deleteButton.Click += OnDeleteHistoryClick;
        var clearButton = new Button { Text = "Очистить", AutoSize = true };
        clearButton.Click += OnClearHistoryClick;

        buttons.Controls.Add(openButton);
        buttons.Controls.Add(deleteButton);
        buttons.Controls.Add(clearButton);

        layout.Controls.Add(searchBar, 0, 0);
        layout.Controls.Add(_historyGrid, 0, 1);
        layout.Controls.Add(buttons, 0, 2);
        return layout;
    }

    // Добавляет подпись и контрол новой строкой в панель параметров.
    private void AddParamControl(string caption, Control control)
    {
        if (string.IsNullOrEmpty(caption))
        {
            control.Dock = DockStyle.Top;
            control.Margin = new Padding(3, 0, 3, 8);

            _paramsLayout.Controls.Add(control, 0, _paramRow);
            _paramsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _paramRow++;
            _paramsLayout.RowCount = _paramRow;
            return;
        }

        AddParamControl(MakeCaption(caption), control);
    }

    private void AddParamControl(Label captionLabel, Control control)
    {
        control.Dock = DockStyle.Top;
        control.Margin = new Padding(3, 0, 3, 8);

        _paramsLayout.Controls.Add(captionLabel, 0, _paramRow);
        _paramsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _paramRow++;

        _paramsLayout.Controls.Add(control, 0, _paramRow);
        _paramsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _paramRow++;

        _paramsLayout.RowCount = _paramRow;
    }

    private static Label MakeCaption(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Anchor = AnchorStyles.Left,
        Margin = new Padding(3, 4, 3, 2)
    };

    // ---------------------------------------------------------------------
    // События
    // ---------------------------------------------------------------------

    private void WireEvents()
    {
        _templateCombo.SelectedIndexChanged += (_, _) => UpdateDynamicPanel();
        _wordCountBar.ValueChanged += (_, _) =>
            _wordCountLabel.Text = $"Объем: ~{SelectedWordCount} слов";
        _temperatureBar.ValueChanged += (_, _) =>
            _temperatureLabel.Text = $"Температура: {SelectedTemperature:0.0}";
        _generateButton.Click += OnGenerateClick;
        _editorBox.TextChanged += (_, _) => UpdateStatistics();
        _historySearchBox.TextChanged += (_, _) => RefreshHistoryGrid();
        Load += async (_, _) => await LoadHistoryAsync();

        // Издатель-подписчик: строка состояния слушает оба сервиса.
        _openAiService.StatusChanged += OnStatusChanged;
        _mockAiService.StatusChanged += OnStatusChanged;

        // Издатель-подписчик: таблица истории реагирует на новые записи.
        _historyStorage.RecordAdded += OnRecordAdded;
    }

    // При закрытии окна отменяем активную генерацию и отписываемся от событий сервисов,
    // чтобы не поймать ObjectDisposedException после уничтожения формы.
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _generationCts?.Cancel();
        _openAiService.StatusChanged -= OnStatusChanged;
        _mockAiService.StatusChanged -= OnStatusChanged;
        _historyStorage.RecordAdded -= OnRecordAdded;
        base.OnFormClosing(e);
    }

    private void OnStatusChanged(string message)
    {
        if (IsDisposed || !IsHandleCreated)
        {
            return;
        }

        if (InvokeRequired)
        {
            BeginInvoke(new Action<string>(OnStatusChanged), message);
            return;
        }
        _statusLabel.Text = message;
    }

    private void OnRecordAdded(GenerationRecord record)
    {
        if (IsDisposed || !IsHandleCreated)
        {
            return;
        }

        if (InvokeRequired)
        {
            BeginInvoke(new Action<GenerationRecord>(OnRecordAdded), record);
            return;
        }
        _history.Add(record);
        RefreshHistoryGrid();
    }

    private async void OnGenerateClick(object? sender, EventArgs e)
    {
        // Повторное нажатие во время генерации останавливает ее.
        if (_isGenerating)
        {
            _generationCts?.Cancel();
            return;
        }

        // Первичная валидация в UI для мгновенного отклика.
        if (SelectedTemplateType != TemplateType.TextTransform && string.IsNullOrWhiteSpace(_topicBox.Text))
        {
            ShowError("Укажите тему генерации.");
            return;
        }

        var create = TemplateFactory.Create(SelectedTemplateType);
        if (!create.IsSuccess || create.Data is null)
        {
            ShowError(create.ErrorMessage);
            return;
        }

        var template = create.Data;
        template.Topic = _topicBox.Text.Trim();
        template.Tone = SelectedTone;
        template.TargetWordCount = SelectedWordCount;
        template.Language = SelectedLanguage;
        template.Temperature = SelectedTemperature;
        ApplyTemplateSpecifics(template);

        var validation = template.Validate();
        if (!validation.IsSuccess)
        {
            ShowError(validation.ErrorMessage);
            return;
        }

        var promptResult = template.BuildPrompt();
        if (!promptResult.IsSuccess || promptResult.Data is null)
        {
            ShowError(promptResult.ErrorMessage);
            return;
        }

        _isGenerating = true;
        _generateButton.Text = "Остановить";
        _progressBar.Visible = true;
        _statusLabel.Text = "Генерация...";

        var cts = new CancellationTokenSource();
        _generationCts = cts;

        try
        {
            var result = await ActiveService.GenerateTextAsync(
                promptResult.Data, template.Temperature, _settings, cts.Token);

            if (IsDisposed)
            {
                return;
            }

            // Отмена пользователем — штатный сценарий: без всплывающего окна с ошибкой.
            if (!result.IsSuccess)
            {
                if (cts.IsCancellationRequested)
                {
                    _statusLabel.Text = "Генерация отменена пользователем.";
                }
                else
                {
                    ShowError(result.ErrorMessage);
                }
                return;
            }

            var text = result.Data ?? string.Empty;
            _editorBox.Text = text;

            var record = new GenerationRecord
            {
                TemplateName = template.DisplayName,
                Topic = template.Topic,
                Tone = ToneTitle(template.Tone),
                Temperature = template.Temperature,
                ResultText = text
            };
            _lastRecord = record;

            var appendResult = await _historyStorage.AppendAsync(record);
            if (!IsDisposed && !appendResult.IsSuccess)
            {
                ShowError(appendResult.ErrorMessage);
            }
        }
        finally
        {
            _generationCts = null;
            cts.Dispose();
            _isGenerating = false;

            if (!IsDisposed)
            {
                _generateButton.Text = "Сгенерировать";
                _progressBar.Visible = false;
            }
        }
    }

    private void OnCopyClick(object? sender, EventArgs e)
    {
        if (string.IsNullOrEmpty(_editorBox.Text))
        {
            ShowError("Нет текста для копирования.");
            return;
        }

        try
        {
            Clipboard.SetText(_editorBox.Text);
            _statusLabel.Text = "Текст скопирован в буфер обмена.";
        }
        catch (ExternalException ex)
        {
            ShowError($"Не удалось скопировать текст: {ex.Message}");
        }
    }

    private async Task ExportAsync(IContentExporter exporter)
    {
        if (string.IsNullOrWhiteSpace(_editorBox.Text))
        {
            ShowError("Редактор пуст — сначала сгенерируйте текст.");
            return;
        }

        // Метаданные берутся из последней генерации, а не из полей формы:
        // в режиме рерайта поле темы пусто, а запись истории уже содержит корректную.
        var record = _lastRecord is not null
            ? new GenerationRecord
            {
                TemplateName = _lastRecord.TemplateName,
                Topic = _lastRecord.Topic,
                Tone = _lastRecord.Tone,
                Temperature = _lastRecord.Temperature,
                ResultText = _editorBox.Text
            }
            : new GenerationRecord
            {
                TemplateName = CurrentTemplateDisplayName(),
                Topic = _topicBox.Text.Trim(),
                Tone = ToneTitle(SelectedTone),
                Temperature = SelectedTemperature,
                ResultText = _editorBox.Text
            };

        using var dialog = new SaveFileDialog
        {
            Filter = $"{exporter.Description} (*.{exporter.Extension})|*.{exporter.Extension}",
            FileName = $"content.{exporter.Extension}",
            DefaultExt = exporter.Extension
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        var result = await exporter.ExportAsync(record, dialog.FileName);
        if (!result.IsSuccess)
        {
            ShowError(result.ErrorMessage);
            return;
        }

        _statusLabel.Text = $"Экспорт выполнен: {dialog.FileName}";
    }

    private void OnOpenInEditorClick(object? sender, EventArgs e)
    {
        if (_historyGrid.CurrentRow?.Tag is not GenerationRecord record)
        {
            ShowError("Выберите запись в истории.");
            return;
        }

        _editorBox.Text = record.ResultText;
        _lastRecord = record;
        _tabs.SelectedTab = _editorTab;
    }

    private async void OnDeleteHistoryClick(object? sender, EventArgs e)
    {
        if (_historyGrid.CurrentRow?.Tag is not GenerationRecord record)
        {
            ShowError("Выберите запись в истории.");
            return;
        }

        // Сначала фиксируем удаление на диске, потом обновляем интерфейс:
        // при ошибке сохранения грид не разойдется с файлом истории.
        var remaining = _history.Where(r => !ReferenceEquals(r, record)).ToList();

        var result = await _historyStorage.SaveAsync(remaining);
        if (!result.IsSuccess)
        {
            ShowError(result.ErrorMessage);
            return;
        }

        _history.Remove(record);
        RefreshHistoryGrid();
    }

    private async void OnClearHistoryClick(object? sender, EventArgs e)
    {
        if (_history.Count == 0)
        {
            return;
        }

        var answer = MessageBox.Show(
            this,
            "Очистить всю историю генераций?",
            "Подтверждение",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);
        if (answer != DialogResult.Yes)
        {
            return;
        }

        // Сначала очищаем файл на диске, потом сбрасываем таблицу в UI.
        var result = await _historyStorage.SaveAsync(new List<GenerationRecord>());
        if (!result.IsSuccess)
        {
            ShowError(result.ErrorMessage);
            return;
        }

        _history.Clear();
        _historySearchBox.Clear();
        RefreshHistoryGrid();
    }

    private void OnSettingsClick(object? sender, EventArgs e)
    {
        using var form = new SettingsForm(_settingsStorage, _settings);
        if (form.ShowDialog(this) == DialogResult.OK && form.ResultSettings is not null)
        {
            _settings = form.ResultSettings;
            ApplyUiFont();
            RefreshModeIndicator();
            _statusLabel.Text = "Настройки подключения обновлены.";
        }
    }

    // ---------------------------------------------------------------------
    // Вспомогательные методы
    // ---------------------------------------------------------------------

    private async Task LoadHistoryAsync()
    {
        var result = await _historyStorage.LoadAsync();
        if (!result.IsSuccess)
        {
            _statusLabel.Text = result.ErrorMessage;
            return;
        }

        _history.Clear();
        foreach (var record in result.Data ?? new List<GenerationRecord>())
        {
            _history.Add(record);
        }

        RefreshHistoryGrid();
    }

    // Отображение истории с фильтрацией через IHistoryStorage.Filter и делегат Func<GenerationRecord, bool>.
    private void RefreshHistoryGrid()
    {
        var query = _historySearchBox.Text.Trim();
        List<GenerationRecord> visibleRecords;

        if (string.IsNullOrEmpty(query))
        {
            visibleRecords = _history;
        }
        else
        {
            var filtered = _historyStorage.Filter(
                _history,
                record =>
                    record.Topic.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || record.TemplateName.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || record.Tone.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || record.ResultText.Contains(query, StringComparison.OrdinalIgnoreCase));

            if (!filtered.IsSuccess || filtered.Data is null)
            {
                ShowError(filtered.ErrorMessage);
                return;
            }

            visibleRecords = filtered.Data;
        }

        _historyGrid.Rows.Clear();
        foreach (var record in visibleRecords)
        {
            AddHistoryRow(record);
        }
    }

    private void AddHistoryRow(GenerationRecord record)
    {
        var index = _historyGrid.Rows.Add(
            record.CreatedAt.ToLocalTime().ToString("dd.MM.yyyy HH:mm"),
            record.TemplateName,
            record.Topic,
            record.Tone);
        _historyGrid.Rows[index].Tag = record;
    }

    private void UpdateStatistics()
    {
        var stats = TextStatisticsCalculator.Calculate(_editorBox.Text);
        _statsLabel.Text =
            $"Символов: {stats.TotalCharacters} | Без пробелов: {stats.CharactersWithoutSpaces} | Слов: {stats.WordCount}";
    }

    // Применяет размер шрифта из настроек ко всему окну: дочерние контролы наследуют
    // шрифт формы, поэтому отдельных правок в разметке не требуется.
    private void ApplyUiFont()
    {
        Font = UiFont.Create();

        if (_toolStrip is not null)
        {
            _toolStrip.Font = Font;
        }

        if (_statusStrip is not null)
        {
            _statusStrip.Font = Font;
        }

        if (_editorBox is not null)
        {
            _editorBox.Font = UiFont.CreateEditor();
        }

        if (_historyGrid is not null && _historyGrid.Rows.Count > 0)
        {
            _historyGrid.AutoResizeRows(DataGridViewAutoSizeRowsMode.AllCellsExceptHeaders);
        }
    }

    private void RefreshModeIndicator() => _modeLabel.Text = DescribeMode();

    private string DescribeMode()
    {
        if (_settings.UseMockService)
        {
            return "Режим: Mock-заглушка";
        }

        if (string.IsNullOrWhiteSpace(_settings.BaseUrl))
        {
            return "Режим: не настроен";
        }

        if (Uri.TryCreate(_settings.BaseUrl, UriKind.Absolute, out var uri))
        {
            var authority = uri.IsDefaultPort ? uri.Host : $"{uri.Host}:{uri.Port}";
            var isLocal = uri.IsLoopback || uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase);
            return isLocal ? $"Режим: Локальный ({authority})" : $"Режим: Облачный ({authority})";
        }

        return $"Режим: {_settings.BaseUrl}";
    }

    private string CurrentTemplateDisplayName()
    {
        var create = TemplateFactory.Create(SelectedTemplateType);
        return create.IsSuccess && create.Data is not null ? create.Data.DisplayName : "Контент";
    }

    // Панели параметров создаются один раз на каждый шаблон и переключаются видимостью,
    // поэтому введенные значения сохраняются при смене шаблона туда и обратно.
    private readonly Dictionary<TemplateType, TableLayoutPanel> _templatePanels = new();

    private void UpdateDynamicPanel()
    {
        _dynamicPanel.SuspendLayout();

        var selected = SelectedTemplateType;
        foreach (var (type, panel) in _templatePanels)
        {
            panel.Visible = type == selected;
        }

        if (!_templatePanels.TryGetValue(selected, out var active))
        {
            active = BuildTemplatePanel(selected);
            _templatePanels.Add(selected, active);
            _dynamicPanel.Controls.Add(active);
            active.Visible = true;
        }

        _dynamicPanel.ResumeLayout();
    }

    // Создание панели специфичных полей одного шаблона.
    private TableLayoutPanel BuildTemplatePanel(TemplateType type)
    {
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 2,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Visible = false
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        switch (type)
        {
            case TemplateType.Article:
                _articleKeywords = new TextBox();
                _articleSections = new NumericUpDown { Minimum = 1, Maximum = 10, Value = 3 };
                _articleConclusion = new CheckBox { Text = "Добавить заключение", Checked = true, AutoSize = true };
                AddDynamicRow(grid, "Ключевые слова:", _articleKeywords);
                AddDynamicRow(grid, "Разделов (1-10):", _articleSections);
                AddDynamicRow(grid, string.Empty, _articleConclusion);
                break;

            case TemplateType.SocialPost:
                _socialPlatform = new TextBox { Text = "Telegram" };
                _socialHashtags = new CheckBox { Text = "Добавить хештеги", Checked = true, AutoSize = true };
                _socialEmoji = new CheckBox { Text = "Использовать эмодзи", Checked = true, AutoSize = true };
                AddDynamicRow(grid, "Площадка:", _socialPlatform);
                AddDynamicRow(grid, string.Empty, _socialHashtags);
                AddDynamicRow(grid, string.Empty, _socialEmoji);
                break;

            case TemplateType.Email:
                _emailRecipient = new TextBox { Text = "Партнер" };
                _emailPurpose = new TextBox();
                _emailCta = new TextBox();
                AddDynamicRow(grid, "Получатель:", _emailRecipient);
                AddDynamicRow(grid, "Цель письма:", _emailPurpose);
                AddDynamicRow(grid, "Призыв к действию:", _emailCta);
                break;

            case TemplateType.TextTransform:
                _transformSource = new TextBox
                {
                    Multiline = true,
                    ScrollBars = ScrollBars.Vertical,
                    Height = 110
                };
                _transformGoal = new TextBox { Text = "Сделать глубокий рерайт с сохранением исходного смысла" };
                AddDynamicRow(grid, "Исходный текст:", _transformSource);
                AddDynamicRow(grid, "Цель обработки:", _transformGoal);
                break;
        }

        return grid;
    }

    private static void AddDynamicRow(TableLayoutPanel grid, string caption, Control control)
    {
        control.Dock = DockStyle.Top;
        control.Margin = new Padding(3, 0, 3, 6);

        var row = grid.RowCount;
        grid.Controls.Add(MakeCaption(caption), 0, row);
        grid.Controls.Add(control, 1, row);
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowCount = row + 1;
    }

    // Перенос значений динамических полей в объект шаблона.
    private void ApplyTemplateSpecifics(ContentTemplate template)
    {
        switch (template)
        {
            case ArticleTemplate article:
                article.Keywords = _articleKeywords?.Text.Trim() ?? string.Empty;
                article.SectionsCount = _articleSections is null ? 3 : (int)_articleSections.Value;
                article.IncludeConclusion = _articleConclusion?.Checked ?? false;
                break;

            case SocialPostTemplate social:
                social.Platform = _socialPlatform?.Text.Trim() ?? "Telegram";
                social.IncludeHashtags = _socialHashtags?.Checked ?? false;
                social.IncludeEmoji = _socialEmoji?.Checked ?? false;
                break;

            case EmailTemplate email:
                email.Recipient = _emailRecipient?.Text.Trim() ?? string.Empty;
                email.Purpose = _emailPurpose?.Text.Trim() ?? string.Empty;
                email.CallToAction = _emailCta?.Text.Trim() ?? string.Empty;
                break;

            case TextTransformTemplate transform:
                transform.SourceText = _transformSource?.Text.Trim() ?? string.Empty;
                transform.TransformationGoal = _transformGoal?.Text.Trim() ?? string.Empty;
                break;
        }
    }

    private static string ToneTitle(ToneOfVoice tone) => tone switch
    {
        ToneOfVoice.Official => "Официальный",
        ToneOfVoice.Friendly => "Дружелюбный",
        ToneOfVoice.Expert => "Экспертный",
        ToneOfVoice.Sales => "Продающий",
        ToneOfVoice.Humorous => "С юмором",
        _ => tone.ToString()
    };

    private void ShowError(string message)
    {
        _statusLabel.Text = message;
        MessageBox.Show(this, message, "Внимание", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    // Обертка над значением перечисления с русской подписью для ComboBox.
    private sealed class EnumOption<T> where T : struct, Enum
    {
        public T Value { get; }
        private readonly string _title;

        public EnumOption(T value, string title)
        {
            Value = value;
            _title = title;
        }

        public override string ToString() => _title;
    }
}
