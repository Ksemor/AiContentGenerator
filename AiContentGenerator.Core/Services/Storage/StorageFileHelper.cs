namespace AiContentGenerator.Core.Services.Storage;

// Общая логика для JSON-хранилищ: единая папка данных приложения и атомарная запись
internal static class StorageFileHelper
{
    private const string AppFolderName = "AiContentGenerator";

    // Папка %APPDATA%\AiContentGenerator (общая с настройками шрифта UI),
    // с запасным вариантом рядом с исполняемым файлом
    public static string GetFilePath(string fileName)
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var folder = string.IsNullOrEmpty(appData)
            ? AppContext.BaseDirectory
            : Path.Combine(appData, AppFolderName);

        return Path.Combine(folder, fileName);
    }

    // Атомарная запись: сначала во временный файл в той же папке, затем замена целевого файла
    public static async Task WriteAllTextAtomicAsync(string targetPath, string content)
    {
        var directory = Path.GetDirectoryName(targetPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = $"{targetPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            await File.WriteAllTextAsync(tempPath, content);
            File.Move(tempPath, targetPath, overwrite: true);
        }
        catch
        {
            TryDeleteTempFile(tempPath);
            throw;
        }
    }

    private static void TryDeleteTempFile(string tempPath)
    {
        try
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
