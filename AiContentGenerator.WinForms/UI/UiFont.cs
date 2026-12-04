using System.Drawing;
using System.Windows.Forms;

namespace AiContentGenerator.WinForms.UI;

// Единая точка настройки шрифта интерфейса: размер меняется в окне настроек
// и хранится в %APPDATA% приложения, поэтому применяется при следующем запуске
// и не зависит от прав записи в папку с exe.
internal static class UiFont
{
    public const int MinSize = 8;
    public const int MaxSize = 16;
    public const int DefaultSize = 9;

    private const string EditorFamily = "Consolas";
    private static readonly string FilePath = Path.Combine(GetAppFolder(), "ui-font.txt");

    // Папка данных приложения: %APPDATA%\AiContentGenerator, с запасным вариантом рядом с exe.
    private static string GetAppFolder()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return string.IsNullOrEmpty(appData)
            ? AppContext.BaseDirectory
            : Path.Combine(appData, "AiContentGenerator");
    }

    // Действующий размер шрифта всей программы.
    public static int Size { get; private set; } = Load();

    // Базовый шрифт формы: его наследуют все вложенные контролы.
    public static Font Create() => Create(Size);

    public static Font Create(int size) => new(BaseFamily(), Clamp(size));

    // Моноширинный шрифт редактора — на пункт крупнее базового.
    public static Font CreateEditor() => new(EditorFamily, Size + 1f);

    public static int Clamp(int size) => Math.Clamp(size, MinSize, MaxSize);

    // Применяет размер ко всему интерфейсу и запоминает его для следующего запуска.
    public static void Apply(int size)
    {
        Size = Clamp(size);

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, Size.ToString());
        }
        catch (IOException)
        {
            // Шрифт продолжит работать до конца сессии, даже если файл не сохранился.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static FontFamily BaseFamily() =>
        SystemFonts.MessageBoxFont?.FontFamily ?? FontFamily.GenericSansSerif;

    private static int Load()
    {
        try
        {
            return int.TryParse(File.ReadAllText(FilePath).Trim(), out var size)
                ? Clamp(size)
                : DefaultSize;
        }
        catch (IOException)
        {
            return DefaultSize;
        }
        catch (UnauthorizedAccessException)
        {
            return DefaultSize;
        }
    }
}
