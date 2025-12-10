using Biblioteka.Services;

namespace Biblioteka.Services
{
    public class EmailNotificationBackgroundService : BackgroundService
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<EmailNotificationBackgroundService> _logger;

        public EmailNotificationBackgroundService(
            IServiceProvider serviceProvider,
            ILogger<EmailNotificationBackgroundService> logger)
        {
            _serviceProvider = serviceProvider;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _serviceProvider.CreateScope();
                    var notificationService = scope.ServiceProvider.GetRequiredService<IEmailNotificationService>();

                    // Wysyłaj przypomnienia codziennie o północy
                    await notificationService.SendOverdueRemindersAsync();
                    await notificationService.SendPickupRemindersAsync();
                    await notificationService.ProcessOverdueFinesAsync();

                    _logger.LogInformation("Email notifications processed at {Time}", DateTime.Now);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error processing email notifications");
                }

                // Czekaj 24 godziny przed następnym uruchomieniem
                await Task.Delay(TimeSpan.FromHours(24), stoppingToken);
            }
        }
    }
}

