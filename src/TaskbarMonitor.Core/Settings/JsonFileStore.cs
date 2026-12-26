using System.Text.Encodings.Web;
using System.Text.Json;

namespace TaskbarMonitor.Core.Settings;

/// <summary>Đọc/ghi một đối tượng dạng JSON.</summary>
public sealed class JsonFileStore<T>(string path) where T : class
{
    // Giữ nguyên tiếng Việt trong file thay vì mã hóa thành \u....
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Trả về null nếu chưa có file hoặc file hỏng. File hỏng được giữ lại thành .bad.</summary>
    public T? Load()
    {
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
        catch (JsonException)
        {
            File.Move(path, path + ".bad", overwrite: true);
            return null;
        }
    }

    public void Save(T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        // Ghi ra file tạm rồi đổi tên, để mất điện giữa chừng không làm hỏng file cũ.
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(value, Options));
        File.Move(temporary, path, overwrite: true);
    }
}
