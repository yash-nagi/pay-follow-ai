using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PayFollowAI.Models;
using PayFollowAI.Services.Data;

namespace PayFollowAI.Controllers;

[Authorize(Roles = "Admin,User")]
public class InvoiceDetailController(
    InvoiceDataService invoiceDataService,
    FollowUpDataService followUpDataService,
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Detail(string number)
    {
        if (string.IsNullOrWhiteSpace(number))
            return BadRequest(new { message = "An invoice number is required." });

        var detail = await invoiceDataService.GetDetailAsync(number);
        if (detail is null)
            return NotFound(new { message = "Invoice not found." });

        var followUps = await followUpDataService.GetByInvoiceIdAsync(detail.InvoiceId);
        return Ok(new
        {
            detail.InvoiceId,
            detail.Number,
            detail.CustomerName,
            detail.Email,
            detail.Amount,
            outstanding = detail.Amount - detail.AmountPaid,
            detail.AmountPaid,
            dueDate = detail.DueDate,
            detail.Status,
            detail.Score,
            scoreBreakdown = new
            {
                daysOverdue = detail.DaysOverdueScore,
                invoiceValue = detail.InvoiceValueScore,
                responseHistory = detail.ResponseHistoryScore,
                paymentPattern = detail.PaymentPatternScore
            },
            followUps = followUps.Select(followUp => new
            {
                followUp.Id,
                followUp.Type,
                followUp.Tone,
                followUp.Message,
                followUp.Status,
                followUp.CreatedAt,
                followUp.ScheduledAt,
                followUp.SentAt
            })
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AiSetReminder([FromBody] AiReminderRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Number))
            return BadRequest(new { message = "An invoice number is required." });
        if (request.ScheduledAt is null)
            return BadRequest(new { message = "Select a reminder date and time." });

        var detail = await invoiceDataService.GetDetailAsync(request.Number);
        if (detail is null)
            return NotFound(new { message = "Invoice not found." });

        var endpoint = configuration["AiReminder:Endpoint"];
        if (string.IsNullOrWhiteSpace(endpoint))
            return StatusCode(503, new { message = "AI reminder service is unavailable. Please try again later." });

        var tone = string.IsNullOrWhiteSpace(request.Tone) ? "Friendly" : request.Tone.Trim();
        var payload = new
        {
            reminderDateTime = request.ScheduledAt,
            instructions = string.IsNullOrWhiteSpace(request.Instructions)
                ? null
                : request.Instructions.Trim(),
            tone,
            invoiceNumber = detail.Number
        };

        try
        {
            using var client = httpClientFactory.CreateClient("AiInsights");
            using var response = await client.PostAsJsonAsync(endpoint, payload);
            if (!response.IsSuccessStatusCode)
                return StatusCode(502, new { message = "The AI reminder could not be created. Please try again later." });

            var responseBody = await response.Content.ReadAsStringAsync();
            if (!TryExtractMessage(responseBody, out var message))
                return StatusCode(502, new { message = "The AI reminder response was empty. Please try again later." });

            var followUp = await followUpDataService.InsertAsync(new FollowUp
            {
                InvoiceId = detail.InvoiceId,
                Type = "AI reminder",
                Tone = tone,
                Message = message,
                Status = "Scheduled",
                CreatedAt = DateTime.Now,
                ScheduledAt = request.ScheduledAt
            });

            return Ok(new
            {
                message = "AI reminder scheduled.",
                responseMessage = message,
                followUp = new
                {
                    followUp.Id,
                    followUp.Type,
                    followUp.Tone,
                    followUp.Message,
                    followUp.Status,
                    followUp.CreatedAt,
                    followUp.ScheduledAt
                }
            });
        }
        catch (HttpRequestException)
        {
            return StatusCode(502, new { message = "The AI reminder could not be created. Please try again later." });
        }
        catch (TaskCanceledException)
        {
            return StatusCode(502, new { message = "The AI reminder timed out. Please try again later." });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAsPaid([FromBody] MarkAsPaidRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Number))
            return BadRequest(new { message = "An invoice number is required." });

        var invoice = await invoiceDataService.MarkAsPaidAsync(request.Number);
        if (invoice is null)
            return NotFound(new { message = "Invoice not found." });

        var followUp = await followUpDataService.UpsertEventAsync(
            invoice.Id,
            "Payment marked",
            "Paid",
            $"{invoice.Number} marked as paid",
            "Completed");

        return Ok(new
        {
            message = "Invoice marked as paid.",
            number = invoice.Number,
            status = invoice.Status,
            amountPaid = invoice.AmountPaid,
            outstanding = invoice.Amount - invoice.AmountPaid,
            followUp = new
            {
                followUp.Id,
                followUp.Type,
                followUp.Tone,
                followUp.Message,
                followUp.Status,
                followUp.CreatedAt
            }
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveAndSend([FromBody] ApproveAndSendRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Number))
            return BadRequest(new { message = "An invoice number is required." });
        if (string.IsNullOrWhiteSpace(request.Message))
            return BadRequest(new { message = "Write an email draft before sending." });

        var detail = await invoiceDataService.GetDetailAsync(request.Number);
        if (detail is null)
            return NotFound(new { message = "Invoice not found." });

        var endpoint = configuration["SentEmail:Endpoint"];
        if (string.IsNullOrWhiteSpace(endpoint))
            return StatusCode(503, new { message = "Email service is unavailable. Please try again later." });

        var payload = new
        {
            invoiceNumber = detail.Number,
            customerName = detail.CustomerName,
            email = detail.Email,
            subject = $"Payment reminder for invoice {detail.Number}",
            message = request.Message.Trim(),
            tone = string.IsNullOrWhiteSpace(request.Tone) ? detail.Status : request.Tone.Trim()
        };

        try
        {
            using var client = httpClientFactory.CreateClient("AiInsights");
            using var response = await client.PostAsJsonAsync(endpoint, payload);
            if (!response.IsSuccessStatusCode)
                return StatusCode(502, new { message = "The email could not be sent. Please try again later." });

            var followUp = await followUpDataService.UpsertEventAsync(
                detail.InvoiceId,
                "Reminder sent",
                payload.tone,
                payload.message,
                "Sent");

            return Ok(new
            {
                message = "Email sent successfully.",
                followUp = new
                {
                    followUp.Id,
                    followUp.Type,
                    followUp.Tone,
                    followUp.Message,
                    followUp.Status,
                    followUp.CreatedAt,
                    followUp.SentAt
                }
            });
        }
        catch (HttpRequestException)
        {
            return StatusCode(502, new { message = "The email could not be sent. Please try again later." });
        }
        catch (TaskCanceledException)
        {
            return StatusCode(502, new { message = "The email request timed out. Please try again later." });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RecordEvent([FromBody] InvoiceFollowUpRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Number))
            return BadRequest(new { message = "An invoice number is required." });
        if (string.IsNullOrWhiteSpace(request.Type) ||
            string.IsNullOrWhiteSpace(request.Message))
            return BadRequest(new { message = "Follow-up details are required." });

        var detail = await invoiceDataService.GetDetailAsync(request.Number);
        if (detail is null)
            return NotFound(new { message = "Invoice not found." });

        var followUp = await followUpDataService.InsertAsync(new FollowUp
        {
            InvoiceId = detail.InvoiceId,
            Type = request.Type.Trim(),
            Tone = string.IsNullOrWhiteSpace(request.Tone) ? detail.Status : request.Tone.Trim(),
            Message = request.Message.Trim(),
            Status = string.IsNullOrWhiteSpace(request.Status) ? "Completed" : request.Status.Trim(),
            CreatedAt = DateTime.Now
        });

        return Ok(new
        {
            followUp.Id,
            followUp.Type,
            followUp.Tone,
            followUp.Message,
            followUp.Status,
            followUp.CreatedAt
        });
    }

    private static bool TryExtractMessage(string payload, out string message)
    {
        message = string.Empty;
        if (string.IsNullOrWhiteSpace(payload))
            return false;

        try
        {
            using var document = JsonDocument.Parse(payload);
            return TryExtractMessage(document.RootElement, out message);
        }
        catch (JsonException)
        {
            message = payload.Trim();
            return !string.IsNullOrWhiteSpace(message);
        }
    }

    private static bool TryExtractMessage(JsonElement element, out string message)
    {
        message = string.Empty;
        if (element.ValueKind == JsonValueKind.String)
        {
            message = element.GetString()?.Trim() ?? string.Empty;
            return message.Length > 0;
        }
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
                if (TryExtractMessage(item, out message))
                    return true;
            return false;
        }
        if (element.ValueKind != JsonValueKind.Object)
            return false;

        foreach (var name in new[] { "message", "summary", "insight", "recommendation", "output", "text", "result" })
        {
            if (element.TryGetProperty(name, out var property) &&
                TryExtractMessage(property, out message))
                return true;
        }

        if (element.TryGetProperty("data", out var data))
            return TryExtractMessage(data, out message);
        return false;
    }

    public sealed record AiReminderRequest(
        string Number,
        DateTime? ScheduledAt,
        string? Tone,
        string? Instructions);

    public sealed record MarkAsPaidRequest(string Number);

    public sealed record ApproveAndSendRequest(
        string Number,
        string Message,
        string? Tone);

    public sealed record InvoiceFollowUpRequest(
        string Number,
        string Type,
        string Tone,
        string Message,
        string Status);
}
