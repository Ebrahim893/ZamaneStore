using ZamaneStore.Modules.Orders.Models;

namespace ZamaneStore.Infrastructure.Services;

public class NtfyService
{
    private readonly HttpClient _httpClient;
    private const string Topic = "zamane-testnotify"; // غيّر ده لحاجة صعبة

    public NtfyService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task SendOrderNotificationAsync(Order order)
    {
        try
        {
            var request = new HttpRequestMessage(HttpMethod.Post,
                $"https://ntfy.sh/{Topic}");

            request.Headers.Add("Title", $"New Order #{order.Id}");
            request.Headers.Add("Priority", "high");
            request.Headers.Add("Tags", "shopping_cart");

            var items = string.Join(", ", order.Items.Select(i => $"{i.Product?.Name} x{i.Quantity}"));

            var message = $"👤 {order.Customer.FullName}\n" +
                          $"📱 {order.Customer.WhatsApp}\n" +
                          $"📍 {order.Customer.Governorate}\n" +
                          $"📦 {items}\n" +
                          $"💰 EGP {order.TotalAmount:N0}";

            request.Content = new StringContent(message);
            await _httpClient.SendAsync(request);
        }
        catch { }
    }
}