using Microsoft.Extensions.Options;
using System.Text.Json;

namespace EpicNotificator
{
    public class BackGroundService(IOptions<TokenOptions> _options) : BackgroundService
    {
        private static readonly HttpClient client = new HttpClient();
        private PeriodicTimer _timer = new(TimeSpan.FromSeconds(5));

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (await _timer.WaitForNextTickAsync(stoppingToken))
            {
                var games = await GetFreeGames();
                foreach (var game in games)
                {
                    var message = $"Game: {game.Title}\nStart date: {game.StartDate}\nEnd date: {game.EndDate}";
                    await SendMessage(message, game.ImageUrl);
                }

                var delay = games.Any() ? games.Max(x => x.EndDate) - DateTime.Now : TimeSpan.FromHours(6);
                _timer.Dispose();
                _timer = new(delay);
            }
        }

        async Task<List<GameInfo>> GetFreeGames()
        {
            var games = new List<GameInfo>();

            try
            {
                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.Add("Accept", "application/json");
                client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0");

                var response = await client.GetAsync("https://store-site-backend-static-ipv4.ak.epicgames.com/freeGamesPromotions?locale=en-US&country=AZ&allowCountries=AZ");

                if (response.IsSuccessStatusCode)
                {
                    var json = await response.Content.ReadAsStringAsync();
                    var data = JsonDocument.Parse(json);

                    var elements = data.RootElement
                        .GetProperty("data")
                        .GetProperty("Catalog")
                        .GetProperty("searchStore")
                        .GetProperty("elements");

                    foreach (var item in elements.EnumerateArray())
                    {
                        if (item.TryGetProperty("promotions", out var promotions) && promotions.ValueKind != JsonValueKind.Null)
                        {
                            if (promotions.TryGetProperty("promotionalOffers", out var promoOffers) && promoOffers.GetArrayLength() > 0)
                            {
                                var firstPromo = promoOffers[0];
                                if (firstPromo.TryGetProperty("promotionalOffers", out var offers) && offers.GetArrayLength() > 0)
                                {
                                    var offer = offers[0];

                                    DateTime startDate = DateTime.Parse(offer.GetProperty("startDate").GetString()!)
                                        .ToUniversalTime()
                                        .AddHours(4);

                                    DateTime endDate = DateTime.Parse(offer.GetProperty("endDate").GetString()!)
                                        .ToUniversalTime()
                                        .AddHours(4);

                                    var title = item.GetProperty("title").GetString();

                                    string imageUrl = null;
                                    if (item.TryGetProperty("keyImages", out var keyImages) &&
                                        keyImages.GetArrayLength() > 0)
                                    {
                                        foreach (var img in keyImages.EnumerateArray())
                                        {
                                            if (img.TryGetProperty("type", out var imgType))
                                            {
                                                var type = imgType.GetString();
                                                if (type == "OfferImageWide" || type == "OfferImageTall")
                                                {
                                                    imageUrl = img.GetProperty("url").GetString();
                                                    break;
                                                }
                                            }
                                        }
                                        if (imageUrl == null) imageUrl = keyImages[0].GetProperty("url").GetString();
                                    }

                                    games.Add(new GameInfo
                                    {
                                        Title = title,
                                        StartDate = startDate,
                                        EndDate = endDate,
                                        ImageUrl = imageUrl
                                    });
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error fetching games: {ex.Message}");
            }
            return games;
        }

        async Task SendMessage(string text, string? photoUrl)
        {
            try
            {
                var method = "sendMessage";

                using var formData = new MultipartFormDataContent();
                formData.Add(new StringContent(_options.Value.ChanelChatId), "chat_id");

                if (!string.IsNullOrEmpty(photoUrl))
                {
                    method = "sendPhoto";
                    formData.Add(new StringContent(photoUrl), "photo");
                    formData.Add(new StringContent(text), "caption");
                }
                else
                {
                    formData.Add(new StringContent(text), "text");
                }
                var url = $"https://api.telegram.org/bot{_options.Value.TelegramToken}/{method}";
                var response = await client.PostAsync(url, formData);
                response.EnsureSuccessStatusCode();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Fault: {ex.Message}");
                return;
            }
        }
    }
}