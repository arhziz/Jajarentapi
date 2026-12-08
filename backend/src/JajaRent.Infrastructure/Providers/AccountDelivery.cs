using System.Net.Http.Json;
using System.Text.Json;
using JajaRent.Application;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace JajaRent.Infrastructure;

public sealed class DeliveryOptions
{
    public string Mode { get; set; } = "Disabled";
    public string PickupDirectory { get; set; } = "";
    public string SmtpHost { get; set; } = "";
    public int SmtpPort { get; set; } = 587;
    public string SmtpUser { get; set; } = "";
    public string SmtpPassword { get; set; } = "";
    public string From { get; set; } = "";
    public bool SmsEnabled { get; set; }
}

public sealed class AccountDelivery(DeliveryOptions options, DojahOptions dojah, HttpClient http)
    : IAccountDelivery
{
    public async Task Send(
        string channel,
        string destination,
        string purpose,
        string code,
        CancellationToken ct
    )
    {
        if (options.Mode == "Pickup")
        {
            Directory.CreateDirectory(options.PickupDirectory);
            var path = Path.Combine(options.PickupDirectory, Guid.NewGuid() + ".json");
            await File.WriteAllTextAsync(
                path,
                JsonSerializer.Serialize(
                    new
                    {
                        channel,
                        destination,
                        purpose,
                        code,
                    }
                ),
                ct
            );
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            return;
        }
        if (channel == "phone")
        {
            if (!options.SmsEnabled || string.IsNullOrWhiteSpace(dojah.SecretKey))
                throw new ApiException(503, "SMS verification is not configured.");
            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                "https://api.dojah.io/api/v1/messaging/sms"
            );
            request.Headers.Add("AppId", dojah.AppId);
            request.Headers.TryAddWithoutValidation("Authorization", dojah.SecretKey);
            request.Content = JsonContent.Create(
                new
                {
                    destination = destination.TrimStart('+'),
                    channel = "sms",
                    sender_id = dojah.SenderId,
                    message = $"JajaRent verification code: {code}",
                }
            );
            using var response = await http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
                throw new ApiException(503, "Verification delivery is temporarily unavailable.");
            return;
        }
        if (options.Mode != "Smtp")
            throw new ApiException(503, "Email delivery is not configured.");
        var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(options.From));
        message.To.Add(MailboxAddress.Parse(destination));
        message.Subject = "JajaRent: " + purpose;
        message.Body = new TextPart("plain")
        {
            Text =
                $"Your JajaRent {purpose} token is:\n{code}\nIf you did not request this, ignore this message.",
        };
        using var client = new SmtpClient();
        await client.ConnectAsync(
            options.SmtpHost,
            options.SmtpPort,
            SecureSocketOptions.StartTls,
            ct
        );
        if (options.SmtpUser.Length > 0)
            await client.AuthenticateAsync(options.SmtpUser, options.SmtpPassword, ct);
        await client.SendAsync(message, ct);
        await client.DisconnectAsync(true, ct);
    }
}
