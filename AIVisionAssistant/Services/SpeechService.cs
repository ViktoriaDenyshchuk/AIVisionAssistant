using Microsoft.CognitiveServices.Speech;
using Microsoft.CognitiveServices.Speech.Audio;

namespace AIVisionAssistant.Services;

public class SpeechService
{
    private readonly string _key;
    private readonly string _region;

    public SpeechService(string key, string region)
    {
        _key = key;
        _region = region;
    }

    public async Task SpeakAsync(string text)
    {
        var config = SpeechConfig.FromSubscription(_key, _region);

        config.SpeechSynthesisLanguage = "uk-UA";
        config.SpeechSynthesisVoiceName = "uk-UA-PolinaNeural";

        using var synthesizer = new SpeechSynthesizer(config);

        var result = await synthesizer.SpeakTextAsync(text);

        if (result.Reason == ResultReason.SynthesizingAudioCompleted)
        {
            System.Diagnostics.Debug.WriteLine(
                "Azure Speech: озвучення успішне."
            );
        }
        else if (result.Reason == ResultReason.Canceled)
        {
            var details =
                SpeechSynthesisCancellationDetails.FromResult(result);

            var errorMessage =
                $"Azure Speech: {details.ErrorCode}. {details.ErrorDetails}";

            System.Diagnostics.Debug.WriteLine(errorMessage);

            throw new Exception(errorMessage);
        }
        else
        {
            throw new Exception(
                $"Неочікуваний результат Azure Speech: {result.Reason}"
            );
        }
    }

    /* public async Task SpeakAsync(string text)
     {
         var config = SpeechConfig.FromSubscription(_key, _region);

         config.SpeechSynthesisLanguage = "uk-UA";
         config.SpeechSynthesisVoiceName = "uk-UA-PolinaNeural";

         using var synthesizer = new SpeechSynthesizer(config);

         await synthesizer.SpeakTextAsync(text);
     }*/

    public async Task<string> RecognizeCommandAsync()
    {
        var config = SpeechConfig.FromSubscription(_key, _region);

        config.SpeechRecognitionLanguage = "uk-UA";

        using var audioConfig = AudioConfig.FromDefaultMicrophoneInput();

        using var recognizer = new SpeechRecognizer(
            config,
            audioConfig
        );

        var result = await recognizer.RecognizeOnceAsync();

        if (result.Reason == ResultReason.RecognizedSpeech)
        {
            return result.Text
                .ToLowerInvariant()
                .Trim();
        }

        return string.Empty;
    }
}
/*using Microsoft.CognitiveServices.Speech;

namespace AIVisionAssistant.Services;

public class SpeechService
{
    private readonly string _key;
    private readonly string _region;

    public SpeechService(string key, string region)
    {
        _key = key;
        _region = region;
    }

    public async Task SpeakAsync(string text)
    {
        var config = SpeechConfig.FromSubscription(_key, _region);
        config.SpeechSynthesisLanguage = "uk-UA";
        config.SpeechSynthesisVoiceName = "uk-UA-PolinaNeural";

        using var synthesizer = new SpeechSynthesizer(config);
        await synthesizer.SpeakTextAsync(text);
    }
    // Розпізнавання голосової команди
    public async Task<string> RecognizeCommandAsync()
    {
        var config = SpeechConfig.FromSubscription(_key, _region);
        config.SpeechRecognitionLanguage = "uk-UA";

        using var recognizer = new SpeechRecognizer(config);

        var result = await recognizer.RecognizeOnceAsync();

        if (result.Reason == ResultReason.RecognizedSpeech)
        {
            return result.Text.ToLower();
        }

        return string.Empty;
    }
}*/