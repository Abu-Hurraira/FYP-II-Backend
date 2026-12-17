using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace FolderManagementSystemAPI.Services;

/// <summary>
/// Builds a simple PDF (title + plain text) with QuestPDF, used for auto-generated folder documents.
/// </summary>
public static class TextPdfGenerator
{
    static TextPdfGenerator()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    /// <summary>
    /// Returns the PDF bytes for the given title and text ("No content available yet." when empty).
    /// </summary>
    public static byte[] Generate(string title, string content)
    {
        var body = string.IsNullOrWhiteSpace(content)
            ? "No content available yet."
            : content;

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(40);
                page.DefaultTextStyle(text => text.FontSize(11).LineHeight(1.4f));

                page.Header()
                    .PaddingBottom(12)
                    .Text(title)
                    .FontSize(18)
                    .Bold()
                    .FontColor(Colors.Green.Darken3);

                page.Content()
                    .Text(body);
            });
        }).GeneratePdf();
    }
}
