using System.Drawing;
using System.Windows.Forms;
using AiContentGenerator.Core.Domain.Models;
using AiContentGenerator.Core.Services.Storage;

namespace AiContentGenerator.WinForms.UI;

// Модальное окно настроек: подключение к AI-серверу и размер шрифта интерфейса.
// Вёрстка полностью программная, без файлов .Designer.cs и .resx.
public sealed class SettingsForm : Form
{
    private readonly ISettingsStorage _settingsStorage;

    private TextBox _baseUrlBox = null!;
    private TextBox _modelBox = null!;
    private TextBox _apiKeyBox = null!;
    private CheckBox _showKeyCheck = null!;
    private CheckBox _mockCheck = null!;
    private NumericUpDown _fontSizeInput = null!;
    private Button _saveButton = null!;
    private Button _cancelButton = null!;

    // Настройки, сформированные после успешного сохранения. null, если пользователь отменил ввод.
    public AppSettings? ResultSettings { get; private set; }

    public SettingsForm(ISettingsStorage settingsStorage, AppSettings? current)
    {
        _settingsStorage = settingsStorage ?? throw new ArgumentNullException(nameof(settingsStorage));
        BuildLayout();
        LoadSettings(current);
    }

    // Программная сборка окна: оно растягивается, а кнопки держатся внизу.
    private void BuildLayout()
    {
        Text = "Настройки";
        Font = UiFont.Create();
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(620, 500);
        MinimumSize = new Size(560, 440);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 6,
            Padding = new Padding(14)
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));     // поля подключения
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));     // кнопки-пресеты
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));     // размер шрифта
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));     // тестовый режим
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); // распорка: держит кнопки внизу
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));     // кнопки

        root.Controls.Add(BuildFieldGrid(), 0, 0);
        root.Controls.Add(BuildPresetsPanel(), 0, 1);
        root.Controls.Add(BuildFontRow(), 0, 2);

        _mockCheck = new CheckBox
        {
            Text = "Тестовый режим (Mock-заглушка)",
            AutoSize = true,
            Margin = new Padding(3, 10, 3, 3)
        };
        root.Controls.Add(_mockCheck, 0, 3);
        root.Controls.Add(BuildButtonsPanel(), 0, 5);

        Controls.Add(root);

        AcceptButton = _saveButton;
        CancelButton = _cancelButton;
    }

    // Сетка подписей и полей ввода. Колонки: подпись | поле | доп. чекбокс.
    private TableLayoutPanel BuildFieldGrid()
    {
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 3,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _baseUrlBox = new TextBox { Dock = DockStyle.Fill };
        // Название модели вводится полностью вручную.
        _modelBox = new TextBox { Dock = DockStyle.Fill };
        _apiKeyBox = new TextBox { Dock = DockStyle.Fill, UseSystemPasswordChar = true };

        _showKeyCheck = new CheckBox
        {
            Text = "Показать ключ",
            AutoSize = true,
            Margin = new Padding(8, 6, 3, 3)
        };
        // Переключение режима отображения ключа.
        _showKeyCheck.CheckedChanged += (_, _) => _apiKeyBox.UseSystemPasswordChar = !_showKeyCheck.Checked;

        AddFieldRow(grid, 0, "Адрес (Base URL):", _baseUrlBox);
        AddFieldRow(grid, 1, "Модель:", _modelBox);

        grid.Controls.Add(CreateLabel("API-ключ:"), 0, 2);
        grid.Controls.Add(_apiKeyBox, 1, 2);
        grid.Controls.Add(_showKeyCheck, 2, 2);

        return grid;
    }

    private static void AddFieldRow(TableLayoutPanel grid, int row, string label, Control field)
    {
        grid.Controls.Add(CreateLabel(label), 0, row);
        grid.Controls.Add(field, 1, row);
    }

    private static Label CreateLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Anchor = AnchorStyles.Left,
        Margin = new Padding(3, 8, 8, 3)
    };

    // Блок кнопок-пресетов: в один клик подставляют адрес сервера и сбрасывают тестовый режим.
    private FlowLayoutPanel BuildPresetsPanel()
    {
        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            Margin = new Padding(3, 10, 3, 3)
        };

        panel.Controls.Add(CreatePresetButton(
            "OpenAI",
            "https://api.openai.com/v1/chat/completions",
            clearKey: false));
        panel.Controls.Add(CreatePresetButton(
            "Локальная",
            "http://localhost:11434/v1/chat/completions",
            clearKey: true));

        return panel;
    }

    // Пресет подставляет только адрес подключения: модель вводится вручную.
    private Button CreatePresetButton(string title, string baseUrl, bool clearKey)
    {
        var button = new Button
        {
            Text = title,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Margin = new Padding(0, 0, 6, 6)
        };
        button.Click += (_, _) =>
        {
            _baseUrlBox.Text = baseUrl;
            if (clearKey)
            {
                _apiKeyBox.Clear();
            }
            _mockCheck.Checked = false;
        };
        return button;
    }

    // Размер шрифта всей программы с живым предпросмотром на этом окне.
    private TableLayoutPanel BuildFontRow()
    {
        var row = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Margin = new Padding(0, 6, 0, 0)
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        _fontSizeInput = new NumericUpDown
        {
            Minimum = UiFont.MinSize,
            Maximum = UiFont.MaxSize,
            Value = UiFont.Size,
            Width = 70,
            Margin = new Padding(3, 4, 8, 3)
        };
        // Предпросмотр: шрифт окна меняется сразу, при отмене ничего не сохраняется.
        // Старый шрифт диспозим: WinForms уже синхронно переключил дочерние контролы на новый.
        _fontSizeInput.ValueChanged += (_, _) =>
        {
            var previous = Font;
            Font = UiFont.Create((int)_fontSizeInput.Value);
            previous.Dispose();
        };

        var hint = new Label
        {
            Text = $"Размер шрифта ({UiFont.MinSize}–{UiFont.MaxSize} пт)",
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            ForeColor = Color.DimGray,
            Margin = new Padding(3, 8, 3, 3)
        };

        row.Controls.Add(CreateLabel("Интерфейс:"), 0, 0);
        row.Controls.Add(_fontSizeInput, 1, 0);
        row.Controls.Add(hint, 2, 0);
        return row;
    }

    private FlowLayoutPanel BuildButtonsPanel()
    {
        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Margin = new Padding(0, 10, 0, 0)
        };

        _saveButton = new Button
        {
            Text = "Сохранить",
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MinimumSize = new Size(100, 32),
            Margin = new Padding(8, 0, 0, 0)
        };
        _saveButton.Click += OnSaveClick;

        _cancelButton = new Button
        {
            Text = "Отмена",
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MinimumSize = new Size(100, 32),
            DialogResult = DialogResult.Cancel
        };

        // RightToLeft: первый добавленный контрол встаёт правее всех.
        panel.Controls.Add(_saveButton);
        panel.Controls.Add(_cancelButton);
        return panel;
    }

    private void LoadSettings(AppSettings? current)
    {
        var settings = current ?? new AppSettings();

        _baseUrlBox.Text = settings.BaseUrl;
        _modelBox.Text = settings.ModelName;
        _apiKeyBox.Text = settings.ApiKey;
        _mockCheck.Checked = settings.UseMockService;
        _fontSizeInput.Value = UiFont.Size;
    }

    // Валидация в UI + сохранение через хранилище. Исключений не бросаем — работаем через OperationResult.
    private async void OnSaveClick(object? sender, EventArgs e)
    {
        var baseUrl = _baseUrlBox.Text.Trim();
        var modelName = _modelBox.Text.Trim();
        var useMock = _mockCheck.Checked;

        // В тестовом режиме сеть не используется, поэтому адрес и модель не обязательны.
        if (!useMock)
        {
            if (string.IsNullOrWhiteSpace(baseUrl))
            {
                ShowValidationError("Укажите адрес сервера (Base URL) или включите тестовый режим.");
                return;
            }

            if (string.IsNullOrWhiteSpace(modelName))
            {
                ShowValidationError("Введите название модели.");
                return;
            }
        }

        var settings = new AppSettings
        {
            BaseUrl = baseUrl,
            ModelName = modelName,
            ApiKey = _apiKeyBox.Text.Trim(),
            UseMockService = useMock
        };

        _saveButton.Enabled = false;
        var result = await _settingsStorage.SaveAsync(settings);
        _saveButton.Enabled = true;

        if (!result.IsSuccess)
        {
            MessageBox.Show(
                this,
                result.ErrorMessage,
                "Не удалось сохранить настройки",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return;
        }

        // Размер шрифта запоминается только вместе с успешно сохраненными настройками.
        UiFont.Apply((int)_fontSizeInput.Value);

        ResultSettings = settings;
        DialogResult = DialogResult.OK;
        Close();
    }

    private void ShowValidationError(string message) =>
        MessageBox.Show(
            this,
            message,
            "Проверьте введённые данные",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning);
}
