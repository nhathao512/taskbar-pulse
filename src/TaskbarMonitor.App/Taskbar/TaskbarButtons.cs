using System.Windows.Automation;

namespace TaskbarMonitor.App.Taskbar;

/// <summary>
/// Tìm mép phải của nút cuối cùng trên taskbar qua UI Automation, API mà trình đọc màn hình dùng.
/// Chỉ lấy vị trí, không đọc tên app.
/// </summary>
internal static class TaskbarButtons
{
    private static readonly Condition IsButton =
        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button);

    /// <summary>Trả về null khi không nhận ra bố cục. Có thể mất hơn 100 ms, đừng gọi trên luồng giao diện.</summary>
    public static int? FindRightEdge(nint taskbar, int trayLeft)
    {
        try
        {
            // Lấy phần tử gốc trước: phần tử lấy trong chế độ chỉ-cache thì không tìm con được.
            var root = AutomationElement.FromHandle(taskbar);

            // CacheRequest: lấy hết thuộc tính trong một lần hỏi, thay vì hỏi Explorer từng nút.
            var request = new CacheRequest { AutomationElementMode = AutomationElementMode.None };
            request.Add(AutomationElement.BoundingRectangleProperty);
            using (request.Activate())
            {
                var edges = root.FindAll(TreeScope.Descendants, IsButton)
                    .Cast<AutomationElement>()
                    .Select(b => b.Cached.BoundingRectangle)
                    .Where(r => !r.IsEmpty && r.Width > 0 && r.Left < trayLeft)
                    .Select(r => (int)Math.Ceiling(r.Right))
                    .ToList();

                // Luôn có ít nhất nút Start; không thấy nút nào nghĩa là bố cục đã khác.
                return edges.Count > 0 ? edges.Max() : null;
            }
        }
        catch (Exception ex) when (ex is ElementNotAvailableException or InvalidOperationException
            or ArgumentException or System.Runtime.InteropServices.COMException or TimeoutException)
        {
            return null; // Explorer đang khởi động lại hoặc không trả lời.
        }
    }
}
