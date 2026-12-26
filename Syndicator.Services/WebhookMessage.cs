using System.Net;
using System.Text;
using System.Text.Json;

namespace Syndicator.Services;

// Render a read-only subset. No sender-supplied markup, styles, media or executable actions.
public sealed record WebhookMessage(string Title, string Html)
{
    private static JsonElement Field(JsonElement node, string name) =>
        node.ValueKind == JsonValueKind.Object && node.TryGetProperty(name, out var value) ? value : default;

    private static string? Text(JsonElement node, string name)
    {
        var value = Field(node, name);
        return value.ValueKind == JsonValueKind.String && value.GetString()!.Trim() is { Length: > 0 } text ? text : null;
    }

    private static IEnumerable<JsonElement> Children(JsonElement node, string name)
    {
        var value = Field(node, name);
        return value.ValueKind == JsonValueKind.Array ? value.EnumerateArray() : [];
    }

    public static WebhookMessage? Parse(JsonElement payload)
    {
        var html = new StringBuilder();
        string? title = null;
        void Paragraph(string? text, bool bold = false)
        {
            if (text == null) return;
            title ??= text;
            html.Append(bold ? "<p><strong>" : "<p>")
                .Append(WebUtility.HtmlEncode(text).ReplaceLineEndings("<br>"))
                .Append(bold ? "</strong></p>" : "</p>");
        }
        void Render(JsonElement node)
        {
            switch (Text(node, "type"))
            {
                case "TextBlock":
                    Paragraph(Text(node, "text"), Text(node, "weight") is "Bolder" or "bolder");
                    break;
                case "FactSet":
                    foreach (var fact in Children(node, "facts"))
                    {
                        if (Text(fact, "title") is not { } label || Text(fact, "value") is not { } value) continue;
                        title ??= label + ": " + value;
                        html.Append("<p><strong>").Append(WebUtility.HtmlEncode(label)).Append("</strong> ")
                            .Append(WebUtility.HtmlEncode(value)).Append("</p>");
                    }
                    break;
                case "Container": case "Column": case "ColumnSet":
                    foreach (var child in Children(node, Text(node, "type") == "ColumnSet" ? "columns" : "items")) Render(child);
                    break;
            }
        }
        void Card(JsonElement card)
        {
            if (Text(card, "type") != "AdaptiveCard") return;
            foreach (var element in Children(card, "body")) Render(element);
        }
        if (Text(payload, "type") == "AdaptiveCard") Card(payload);
        else
        {
            title = Text(payload, "title");
            Paragraph(Text(payload, "text"));
            foreach (var attachment in Children(payload, "attachments")) Card(Field(attachment, "content"));
            if (html.Length == 0) Paragraph(title);
        }
        if (title == null) return null;
        return new(title.Length > 160 ? title[..(char.IsHighSurrogate(title[159]) ? 159 : 160)] + "…" : title, html.ToString());
    }
}
