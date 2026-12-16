using AIVisionAssistant.Services;
using CommunityToolkit.Maui.Core;
using Microsoft.Maui.Networking;
using Microsoft.Maui.Media;

namespace AIVisionAssistant;

public partial class MainPage : ContentPage
{
    private FileResult? _photo;
    private string _lastResultText = "";
    private string _lastSpokenDescription = "";
    private bool _voiceScenarioStarted = false;
    private CancellationTokenSource? _analysisCancellation;
    private bool _isAnalyzing = false;

    private bool _internetWarningShown = false;
    private const string NoInternetMessage =
        "Відсутнє інтернет-з’єднання. Перевірте підключення до мережі та спробуйте ще раз.";

    private static bool HasInternetConnection() =>
        Connectivity.Current.NetworkAccess == NetworkAccess.Internet;

    private async Task<bool> CheckInternetAsync()
    {
        if (HasInternetConnection())
        {
            _internetWarningShown = false;
            return true;
        }

        StatusLabel.Text = NoInternetMessage;
        ResultLabel.Text = NoInternetMessage;
        if (!_internetWarningShown)
        {
            _internetWarningShown = true;
            await SpeakOfflineWarningAsync(NoInternetMessage);
        }
        return false;
    }

    private static async Task SpeakOfflineWarningAsync(string message)
    {
        try
        {
            var locales = await TextToSpeech.Default.GetLocalesAsync();
            var ukrainian = locales.FirstOrDefault(x =>
                x.Language.StartsWith("uk", StringComparison.OrdinalIgnoreCase));
            await TextToSpeech.Default.SpeakAsync(message,
                ukrainian == null ? null : new SpeechOptions { Locale = ukrainian });
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Local TTS ERROR: {ex}");
        }
    }

    private async Task ShowAnalysisErrorAsync(string userMessage, Exception ex)
    {
        System.Diagnostics.Debug.WriteLine(ex);
        if (!HasInternetConnection())
        {
            await CheckInternetAsync();
            return;
        }
        StatusLabel.Text = userMessage;
        // За наявності мережі Azure Speech може бути тимчасово недоступним.
        // Локальне озвучення використовується як резервний варіант.
        await SpeakOfflineWarningAsync(userMessage);
    }


    private readonly VisionService _visionService = new(
   "https://aivisioncaption2026.cognitiveservices.azure.com/",
   "VISION_KEY"
);
    private readonly SpeechService _speechService = new(
    "SPEECH_KEY",
    "germanywestcentral"
);
    private readonly TranslatorService _translatorService = new(
    "TRANSLATOR_KEY",
    "https://api.cognitive.microsofttranslator.com/",
    "germanywestcentral"
    );
    public MainPage()
    {
        InitializeComponent();

    }


    private async Task StartCameraAsync()
    {
        try
        {
            var permission = await Permissions.CheckStatusAsync<Permissions.Camera>();

            if (permission != PermissionStatus.Granted)
            {
                permission = await Permissions.RequestAsync<Permissions.Camera>();
            }

            if (permission != PermissionStatus.Granted)
            {
                StatusLabel.Text = "Необхідно надати доступ до камери.";
                return;
            }

            var cameras = await CameraView.GetAvailableCameras(
                CancellationToken.None);

            var backCamera = cameras.FirstOrDefault(
                camera => camera.Position == CameraPosition.Rear);

            if (backCamera == null)
            {
                StatusLabel.Text = "Задню камеру не знайдено.";
                return;
            }

            CameraView.SelectedCamera = backCamera;

            await CameraView.StartCameraPreview(
                CancellationToken.None);

            StatusLabel.Text = "Камера працює. Відео відображається.";
        }
        catch (Exception ex)
        {
            StatusLabel.Text = $"Помилка запуску камери: {ex.Message}";

            System.Diagnostics.Debug.WriteLine(
                $"Camera ERROR: {ex}");
        }
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        if (_voiceScenarioStarted)
            return;

        _voiceScenarioStarted = true;

        await Task.Delay(500);

        await StartCameraAsync();

        await Task.Delay(500);

        await SpeakAndShowAsync(
            "Доброго дня. Вас вітає застосунок інтелектуального озвучення навколишнього середовища. " +
            "Камера увімкнена. Починаю автоматичний аналіз навколишнього середовища."
        );

        await StartAutomaticAnalysisAsync();
    }
    protected override void OnDisappearing()
    {
        _analysisCancellation?.Cancel();
        base.OnDisappearing();
    }

    private async Task SpeakAndShowAsync(string message)
    {
        StatusLabel.Text = message;
        if (!HasInternetConnection())
        {
            await SpeakOfflineWarningAsync(message);
            return;
        }
        try
        {
            await _speechService.SpeakAsync(message);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            await SpeakOfflineWarningAsync(message);
        }
    }

    private async Task StartVoiceScenarioAsync()
    {
        if (!await CheckInternetAsync()) return;
        var hasPermission = await CheckMicrophonePermissionAsync();

        if (!hasPermission)
        {
            await SpeakAndShowAsync(
                "Для використання голосових команд необхідно надати доступ до мікрофона."
            );
            return;
        }

        StatusLabel.Text = "Очікується голосова команда: фото";

        var command = await _speechService.RecognizeCommandAsync();

        if (string.IsNullOrWhiteSpace(command))
        {
            await SpeakAndShowAsync(
                "Команду не розпізнано. Спробуйте ще раз."
            );
            return;
        }

        StatusLabel.Text = $"Розпізнано команду: {command}";

        if (command.Contains("фото") ||
            command.Contains("сфотограф") ||
            command.Contains("знімок"))
        {
            await SpeakAndShowAsync(
                "Аналізую те, що знаходиться перед вами."
            );

            await AnalyzeCameraFrameAsync();
        }
        else
        {
            await SpeakAndShowAsync(
                "Команду не розпізнано. Для створення фото скажіть фото."
            );
        }
    }
    private async Task TakePhotoAndAnalyzeAsync()
    {
        if (!await CheckInternetAsync()) return;
        try
        {
            _photo = await MediaPicker.Default.CapturePhotoAsync();

            if (_photo == null)
            {
                ResultLabel.Text = "Фото не було зроблено.";
                await SpeakAndShowAsync("Фото не було зроблено.");
                return;
            }

            await SpeakAndShowAsync("Фото зроблено. Зачекайте кілька секунд, виконується аналіз.");

            using var stream = await _photo.OpenReadAsync();

            var englishResult = await _visionService.AnalyzeImageAsync(stream);

            _lastResultText = await _translatorService.TranslateToUkrainianAsync(englishResult);

            ResultLabel.Text = _lastResultText;

            StatusLabel.Text = "Аналіз завершено. Результат озвучується.";

            await _speechService.SpeakAsync(_lastResultText);
            await AskNextActionAsync();
        }
        catch (Exception ex)
        {
            await ShowAnalysisErrorAsync("Виникла помилка під час аналізу зображення.", ex);
        }
    }


    private async Task AnalyzeCameraFrameAsync()
    {
        if (!await CheckInternetAsync()) return;
        try
        {
            StatusLabel.Text = "Аналізую зображення з камери...";

            using var stream = await CameraView.CaptureImage(
                CancellationToken.None);

            if (stream == null)
            {
                StatusLabel.Text = "Не вдалося отримати кадр.";
                return;
            }

            var englishResult =
                await _visionService.AnalyzeImageAsync(stream);

            _lastResultText =
                await _translatorService.TranslateToUkrainianAsync(
                    englishResult);

            ResultLabel.Text = _lastResultText;

            StatusLabel.Text = "Аналіз завершено.";

            await _speechService.SpeakAsync(_lastResultText);
            //await AskNextActionAsync();
        }
        catch (Exception ex)
        {
            await ShowAnalysisErrorAsync("Не вдалося виконати аналіз зображення. Спробуйте ще раз.", ex);
        }
    }


    private async Task TestObjectDetectionAsync()
    {
        if (!await CheckInternetAsync()) return;
        try
        {
            StatusLabel.Text = "Шукаю предмети в кадрі...";

            using var stream = await CameraView.CaptureImage(
                CancellationToken.None);

            if (stream == null)
            {
                StatusLabel.Text = "Не вдалося отримати зображення.";
                return;
            }

            var detectionResult =
                await _visionService.DetectObjectsAsync(stream);

            ResultLabel.Text = detectionResult;

            var ukrainianResult =
                await _translatorService.TranslateToUkrainianAsync(
                    detectionResult);

            ResultLabel.Text = ukrainianResult;

            await _speechService.SpeakAsync(ukrainianResult);
        }
        catch (Exception ex)
        {
            await ShowAnalysisErrorAsync("Не вдалося знайти предмети. Спробуйте ще раз.", ex);
        }
    }


    private async Task StartAutomaticAnalysisAsync()
    {
        if (_analysisCancellation != null)
            return;

        _analysisCancellation = new CancellationTokenSource();
        var token = _analysisCancellation.Token;

        while (!token.IsCancellationRequested)
        {
            try
            {
                if (!_isAnalyzing)
                {
                    _isAnalyzing = true;

                    await AnalyzeCameraFrameAsync();

                    _isAnalyzing = false;
                }

                await Task.Delay(
                    TimeSpan.FromSeconds(5),
                    token
                );
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _isAnalyzing = false;
                System.Diagnostics.Debug.WriteLine(ex);

                try
                {
                    await Task.Delay(
                        TimeSpan.FromSeconds(5),
                        token
                    );
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }

        _analysisCancellation = null;
    }


    private async void OnVoiceCommandClicked(object sender, EventArgs e)
    {
        await StartVoiceScenarioAsync();
    }

    private async void OnTakePhotoClicked(object sender, EventArgs e)
    {
        _analysisCancellation?.Cancel();

        await Task.Delay(1000);

        await TestObjectDetectionAsync();
    }


    private async void OnDetailedDescriptionClicked(
        object sender, EventArgs e)
    {
        var button = (Button)sender;

        if (!button.IsEnabled)
            return;

        button.IsEnabled = false;

        try
        {
            if (!await CheckInternetAsync()) return;

            // Зупиняємо автоматичний цикл,
            // щоб він не запускав новий аналіз.
            _analysisCancellation?.Cancel();

            // Чекаємо завершення поточного аналізу.
            while (_isAnalyzing)
            {
                await Task.Delay(200);
            }

            StatusLabel.Text = "Готую детальний опис оточення...";

            using var stream = await CameraView.CaptureImage(
                CancellationToken.None);

            if (stream == null)
            {
                StatusLabel.Text = "Не вдалося отримати кадр.";
                return;
            }

            var englishDescription =
                await _visionService.AnalyzeDetailedImageAsync(stream);

            var ukrainianDescription =
                await _translatorService.TranslateToUkrainianAsync(
                    englishDescription);

            _lastResultText = ukrainianDescription;

            ResultLabel.Text = ukrainianDescription;
            StatusLabel.Text = "Детальний опис готовий.";

            await _speechService.SpeakAsync(ukrainianDescription);
        }
        catch (Exception ex)
        {
            await ShowAnalysisErrorAsync("Не вдалося отримати детальний опис. Спробуйте ще раз.", ex);
        }
        finally
        {
            button.IsEnabled = true;
        }
    }


    private async void OnSpeakClicked(object sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_lastResultText))
        {
            await SpeakAndShowAsync("Спочатку потрібно зробити фото та отримати результат аналізу.");
            return;
        }

        StatusLabel.Text = "Повторне озвучення результату.";
        await _speechService.SpeakAsync(_lastResultText);
    }
    private async Task<bool> CheckMicrophonePermissionAsync()
    {
        var status = await Permissions.CheckStatusAsync<Permissions.Microphone>();

        if (status != PermissionStatus.Granted)
        {
            status = await Permissions.RequestAsync<Permissions.Microphone>();
        }

        return status == PermissionStatus.Granted;
    }

    private async Task AskNextActionAsync()
    {
        if (!await CheckInternetAsync()) return;
        await SpeakAndShowAsync(
            "Що бажаєте зробити далі? " +
            "Щоб зробити нове фото, скажіть фото. " +
            "Щоб ще раз прослухати результат, скажіть повтори. " +
            "Щоб завершити роботу, скажіть вийти."
        );

        StatusLabel.Text = "Очікується команда: фото, повтори або вийти";

        var command = await _speechService.RecognizeCommandAsync();

        if (string.IsNullOrWhiteSpace(command))
        {
            await SpeakAndShowAsync(
                "Команду не розпізнано. Спробуйте ще раз."
            );

            await AskNextActionAsync();
            return;
        }

        StatusLabel.Text = $"Розпізнано команду: {command}";

        if (command.Contains("фото") ||
            command.Contains("сфотографуй") ||
            command.Contains("знімок"))
        {
            await SpeakAndShowAsync(
                "Аналізую те, що знаходиться перед вами."
            );

            await AnalyzeCameraFrameAsync();
        }
        else if (command.Contains("повтори") ||
                 command.Contains("повторити") ||
                 command.Contains("ще раз") ||
                 command.Contains("озвуч"))
        {
            if (!string.IsNullOrWhiteSpace(_lastResultText))
            {
                await _speechService.SpeakAsync(_lastResultText);

                await AskNextActionAsync();
            }
            else
            {
                await SpeakAndShowAsync(
                    "Немає результату для повторного озвучення."
                );

                await AskNextActionAsync();
            }
        }
        else if (command.Contains("вийти") ||
                 command.Contains("вихід") ||
                 command.Contains("завершити") ||
                 command.Contains("закінчити"))
        {
            await SpeakAndShowAsync(
                "Роботу завершено. Дякую за використання застосунку."
            );

            StatusLabel.Text = "Очікування дій користувача.";
        }
        else
        {
            await SpeakAndShowAsync(
                "Команду не розпізнано. " +
                "Скажіть фото, повтори або вийти."
            );

            await AskNextActionAsync();
        }
    }
}