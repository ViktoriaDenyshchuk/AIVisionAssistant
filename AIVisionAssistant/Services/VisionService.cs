using Azure;
using Azure.AI.Vision.ImageAnalysis;

namespace AIVisionAssistant.Services;

public class VisionService
{
    private readonly ImageAnalysisClient _client;

    public VisionService(string endpoint, string key)
    {
        _client = new ImageAnalysisClient(
            new Uri(endpoint),
            new AzureKeyCredential(key));
    }

    public async Task<string> AnalyzeImageAsync(Stream imageStream)
    {
        var result = await _client.AnalyzeAsync(
            BinaryData.FromStream(imageStream),
            VisualFeatures.Caption | VisualFeatures.Read);

        var textParts = new List<string>();

        if (!string.IsNullOrWhiteSpace(result.Value.Caption?.Text))
        {
            textParts.Add("The scene can be described as follows: " + result.Value.Caption.Text + ".");
        }

        if (result.Value.Read?.Blocks != null && result.Value.Read.Blocks.Count > 0)
        {
            var recognizedText = new List<string>();

            foreach (var block in result.Value.Read.Blocks)
            {
                foreach (var line in block.Lines)
                {
                    recognizedText.Add(line.Text);
                }
            }

            if (recognizedText.Count > 0)
            {
                textParts.Add("The image also contains the following readable text: " + string.Join(" ", recognizedText) + ".");
            }
        }

        if (textParts.Count == 0)
        {
            return "No clear scene description or readable text was detected in the image.";
        }

        return string.Join(" ", textParts);
    }

    public async Task<string> DetectObjectsAsync(Stream imageStream)
    {
        var result = await _client.AnalyzeAsync(
            BinaryData.FromStream(imageStream),
            VisualFeatures.Objects);

        var objects = result.Value.Objects;

        if (objects == null || objects.Values.Count == 0)
        {
            return "No objects were detected.";
        }

        var detectedObjects = new List<string>();

        foreach (var item in objects.Values)
        {
            var box = item.BoundingBox;

            var centerX = box.X + box.Width / 2.0;

            var imageWidth = result.Value.Metadata.Width;

            string position;

            if (centerX < imageWidth / 3.0)
            {
                position = "left";
            }
            else if (centerX > imageWidth * 2.0 / 3.0)
            {
                position = "right";
            }
            else
            {
                position = "center";
            }

            var name = item.Tags.FirstOrDefault()?.Name ?? "unknown object";

            detectedObjects.Add($"{name}: {position}");
        }

        return string.Join("; ", detectedObjects);
    }



    public async Task<string> AnalyzeDetailedImageAsync(Stream imageStream)
    {
        var result = await _client.AnalyzeAsync(
            BinaryData.FromStream(imageStream),
            VisualFeatures.Caption |
            VisualFeatures.DenseCaptions |
            VisualFeatures.Read);

        var descriptions = new List<string>();

        if (!string.IsNullOrWhiteSpace(result.Value.Caption?.Text))
        {
            descriptions.Add(
                "Overall scene: " + result.Value.Caption.Text);
        }

        if (result.Value.DenseCaptions?.Values != null)
        {
            foreach (var item in result.Value.DenseCaptions.Values)
            {
                if (!string.IsNullOrWhiteSpace(item.Text))
                {
                    descriptions.Add(item.Text.Trim());
                }
            }
        }

        if (result.Value.Read?.Blocks != null)
        {
            var lines = new List<string>();

            foreach (var block in result.Value.Read.Blocks)
            {
                foreach (var line in block.Lines)
                {
                    if (!string.IsNullOrWhiteSpace(line.Text))
                        lines.Add(line.Text);
                }
            }

            if (lines.Count > 0)
            {
                descriptions.Add(
                    "Readable text: " + string.Join(" ", lines));
            }
        }

        var uniqueDescriptions = descriptions
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(8)
            .ToList();

        if (uniqueDescriptions.Count == 0)
        {
            return "No detailed description was detected.";
        }

        return string.Join(". ", uniqueDescriptions) + ".";
    }

}