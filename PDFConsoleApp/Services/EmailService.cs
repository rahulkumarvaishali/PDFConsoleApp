using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using AutomatedHTSCheckerApp.Models;

namespace AutomatedHTSCheckerApp.Services
{
    public class EmailService
    {
        private readonly string _smtpServer;
        private readonly int _smtpPort;
        private readonly string _smtpUsername;
        private readonly string _smtpPassword;
        private readonly string _fromEmail;
        private readonly List<string> _recipients;

        public EmailService(string smtpServer = "smtp.gmail.com", int smtpPort = 587, 
            string? smtpUsername = null, string? smtpPassword = null, string? fromEmail = null)
        {
            _smtpServer = smtpServer;
            _smtpPort = smtpPort;
            _smtpUsername = smtpUsername ?? Environment.GetEnvironmentVariable("SMTP_USERNAME") ?? "";
            _smtpPassword = smtpPassword ?? Environment.GetEnvironmentVariable("SMTP_PASSWORD") ?? "";
            _fromEmail = fromEmail ?? Environment.GetEnvironmentVariable("FROM_EMAIL") ?? _smtpUsername;
            
            // Default recipients as per requirements
            _recipients = new List<string>
            {
                "olivia.vaz@babco.com",  // Update with actual email addresses
                "kiki.mudhar@babco.com",
                "babul.reddy@babco.com",
                "rupesh.shah@babco.com"
            };
        }

        public void SendHtsMismatchReport(List<HtsMismatch> mismatches, string pdfFileName)
        {
            if (mismatches.Count == 0)
            {
                Console.WriteLine("No HTS mismatches found. Email not sent.");
                return;
            }

            if (string.IsNullOrWhiteSpace(_smtpUsername) || string.IsNullOrWhiteSpace(_smtpPassword))
            {
                Console.WriteLine("WARNING: SMTP credentials not configured. Email not sent.");
                Console.WriteLine("Please set SMTP_USERNAME and SMTP_PASSWORD environment variables or configure in code.");
                return;
            }

            var message = new MimeMessage();
            message.From.Add(new MailboxAddress("HTS Audit System", _fromEmail));
            
            foreach (var recipient in _recipients)
            {
                message.To.Add(new MailboxAddress("", recipient));
            }

            message.Subject = $"HTS Code Mismatch Alert - {pdfFileName}";

            var body = new TextPart("html")
            {
                Text = GenerateEmailBody(mismatches, pdfFileName)
            };

            message.Body = body;

            try
            {
                using var client = new SmtpClient();
                client.Connect(_smtpServer, _smtpPort, SecureSocketOptions.StartTls);
                client.Authenticate(_smtpUsername, _smtpPassword);
                client.Send(message);
                client.Disconnect(true);

                Console.WriteLine($"Email sent successfully to {_recipients.Count} recipients.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error sending email: {ex.Message}");
                throw;
            }
        }

        private string GenerateEmailBody(List<HtsMismatch> mismatches, string pdfFileName)
        {
            var html = $@"
<!DOCTYPE html>
<html>
<head>
    <style>
        body {{ font-family: Arial, sans-serif; }}
        h2 {{ color: #d32f2f; }}
        table {{ border-collapse: collapse; width: 100%; margin-top: 20px; }}
        th {{ background-color: #f44336; color: white; padding: 12px; text-align: left; }}
        td {{ border: 1px solid #ddd; padding: 10px; }}
        tr:nth-child(even) {{ background-color: #f2f2f2; }}
        .warning {{ color: #d32f2f; font-weight: bold; }}
    </style>
</head>
<body>
    <h2>HTS Code Mismatch Alert</h2>
    <p>This is an automated alert from the HTS Code Checking System.</p>
    <p><strong>PDF File:</strong> {pdfFileName}</p>
    <p><strong>Total Mismatches Found:</strong> {mismatches.Count}</p>
    
    <table>
        <tr>
            <th>SKU</th>
            <th>Description</th>
            <th>HTS Code in PDF</th>
            <th>Correct HTS Code</th>
            <th>Container Number</th>
            <th>Entry Number</th>
        </tr>";

            foreach (var mismatch in mismatches)
            {
                html += $@"
        <tr>
            <td>{mismatch.Sku}</td>
            <td>{mismatch.Description ?? "N/A"}</td>
            <td class=""warning"">{mismatch.HtsCodeFromPdf}</td>
            <td>{mismatch.CorrectHtsCode}</td>
            <td>{mismatch.ContainerNumber ?? "N/A"}</td>
            <td>{mismatch.EntryNumber ?? "N/A"}</td>
        </tr>";
            }

            html += @"
    </table>
    
    <p><em>Please review and take appropriate action to correct the HTS codes with US CBP.</em></p>
</body>
</html>";

            return html;
        }
    }
}

