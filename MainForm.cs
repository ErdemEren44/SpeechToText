using System;
using System.Drawing;
using System.Linq;
using System.Speech.Recognition;
using System.Speech.Synthesis;
using System.Windows.Forms;
using System.Diagnostics;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Web.WebView2.Core;
using System.Text.Json;
using System.IO;
using Vosk;
using NAudio.Wave;
using System.Threading.Tasks;
namespace TextToSpeechApp
{
    public partial class MainForm : Form
    {
        private SpeechSynthesizer synthesizer;
        private SpeechRecognitionEngine recognizer;
        private bool isListening = false;
        // Vosk & NAudio fields
        private Model? voskModel;
        private VoskRecognizer? voskRecognizer;
        private WaveInEvent? waveIn;
        
        // Web Speech API
        private WebView2 webView;
        private bool useWebSpeech = false;
        private bool webViewReady = false;
        private string webViewHtml;
        private Button btnMicTest;
        private CheckBox chkUseWebSpeech;

        // UI Controls
        private TabControl tabControl;
        private TabPage ttsTabPage;
        private TabPage sttTabPage;
        
        // TTS Controls
        private TextBox txtToSpeak;
        private Button btnSpeak;
        private Button btnPause;
        private Button btnResume;
        private Button btnStop;
        private ComboBox cmbVoices;
        private TrackBar trackVolume;
        private TrackBar trackRate;
        private Label lblVolume;
        private Label lblRate;
        private Label lblVolumeValue;
        private Label lblRateValue;
        
        // STT Controls
        private TextBox txtRecognized;
        private Button btnStartListening;
        private Button btnStopListening;
        private Label lblStatus;
        private ListBox lstCommands;

        public MainForm()
        {
            InitializeComponent();
            InitializeSpeech();

            // Sayfa yüklendiğinde bayrağı kaldır
            if (webView != null && webView.CoreWebView2 != null)
            {
                webView.CoreWebView2.DOMContentLoaded += (s, a) =>
                {
                    webViewReady = true;
                };
                // Mikrofon izinlerini otomatik olarak ver
                webView.CoreWebView2.PermissionRequested += (sender, args) =>
                {
                    if (args.PermissionKind == CoreWebView2PermissionKind.Microphone)
                    {
                        args.State = CoreWebView2PermissionState.Allow;
                    }
                };
            }
        }

        private void InitializeComponent()
        {
            this.Text = "Text to Speech & Speech to Text Uygulaması";
            this.Size = new Size(600, 500);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;

            // TabControl
            tabControl = new TabControl();
            tabControl.Dock = DockStyle.Fill;
            this.Controls.Add(tabControl);

            // TTS Tab
            ttsTabPage = new TabPage("Text to Speech");
            tabControl.TabPages.Add(ttsTabPage);
            InitializeTTSTab();

            // STT Tab
            sttTabPage = new TabPage("Speech to Text");
            tabControl.TabPages.Add(sttTabPage);
            InitializeSTTTab();
        }

        private void InitializeTTSTab()
        {
            // Text to speak
            Label lblText = new Label();
            lblText.Text = "Konuşulacak Metin:";
            lblText.Location = new Point(20, 20);
            lblText.Size = new Size(120, 20);
            ttsTabPage.Controls.Add(lblText);

            txtToSpeak = new TextBox();
            txtToSpeak.Location = new Point(20, 45);
            txtToSpeak.Size = new Size(540, 100);
            txtToSpeak.Multiline = true;
            txtToSpeak.ScrollBars = ScrollBars.Vertical;
            txtToSpeak.Text = "Merhaba! Bu bir text to speech uygulamasıdır.";
            ttsTabPage.Controls.Add(txtToSpeak);

            // Voice selection
            Label lblVoice = new Label();
            lblVoice.Text = "Ses Seçimi:";
            lblVoice.Location = new Point(20, 160);
            lblVoice.Size = new Size(80, 20);
            ttsTabPage.Controls.Add(lblVoice);

            cmbVoices = new ComboBox();
            cmbVoices.Location = new Point(110, 158);
            cmbVoices.Size = new Size(200, 25);
            cmbVoices.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbVoices.SelectedIndexChanged += CmbVoices_SelectedIndexChanged;
            ttsTabPage.Controls.Add(cmbVoices);

            // Volume control
            lblVolume = new Label();
            lblVolume.Text = "Ses Seviyesi:";
            lblVolume.Location = new Point(20, 200);
            lblVolume.Size = new Size(80, 20);
            ttsTabPage.Controls.Add(lblVolume);

            trackVolume = new TrackBar();
            trackVolume.Location = new Point(110, 195);
            trackVolume.Size = new Size(150, 45);
            trackVolume.Minimum = 0;
            trackVolume.Maximum = 100;
            trackVolume.Value = 100;
            trackVolume.TickFrequency = 10;
            trackVolume.ValueChanged += TrackVolume_ValueChanged;
            ttsTabPage.Controls.Add(trackVolume);

            lblVolumeValue = new Label();
            lblVolumeValue.Text = "100";
            lblVolumeValue.Location = new Point(270, 200);
            lblVolumeValue.Size = new Size(30, 20);
            ttsTabPage.Controls.Add(lblVolumeValue);

            // Rate control
            lblRate = new Label();
            lblRate.Text = "Konuşma Hızı:";
            lblRate.Location = new Point(20, 250);
            lblRate.Size = new Size(80, 20);
            ttsTabPage.Controls.Add(lblRate);

            trackRate = new TrackBar();
            trackRate.Location = new Point(110, 245);
            trackRate.Size = new Size(150, 45);
            trackRate.Minimum = -10;
            trackRate.Maximum = 10;
            trackRate.Value = 0;
            trackRate.TickFrequency = 2;
            trackRate.ValueChanged += TrackRate_ValueChanged;
            ttsTabPage.Controls.Add(trackRate);

            lblRateValue = new Label();
            lblRateValue.Text = "0";
            lblRateValue.Location = new Point(270, 250);
            lblRateValue.Size = new Size(30, 20);
            ttsTabPage.Controls.Add(lblRateValue);

            // Control buttons
            btnSpeak = new Button();
            btnSpeak.Text = "Konuş";
            btnSpeak.Location = new Point(20, 320);
            btnSpeak.Size = new Size(80, 35);
            btnSpeak.BackColor = Color.LightGreen;
            btnSpeak.Click += BtnSpeak_Click;
            ttsTabPage.Controls.Add(btnSpeak);

            btnPause = new Button();
            btnPause.Text = "Duraklat";
            btnPause.Location = new Point(110, 320);
            btnPause.Size = new Size(80, 35);
            btnPause.BackColor = Color.LightYellow;
            btnPause.Click += BtnPause_Click;
            ttsTabPage.Controls.Add(btnPause);

            btnResume = new Button();
            btnResume.Text = "Devam Et";
            btnResume.Location = new Point(200, 320);
            btnResume.Size = new Size(80, 35);
            btnResume.BackColor = Color.LightBlue;
            btnResume.Click += BtnResume_Click;
            ttsTabPage.Controls.Add(btnResume);

            btnStop = new Button();
            btnStop.Text = "Durdur";
            btnStop.Location = new Point(290, 320);
            btnStop.Size = new Size(80, 35);
            btnStop.BackColor = Color.LightCoral;
            btnStop.Click += BtnStop_Click;
            ttsTabPage.Controls.Add(btnStop);
        }

        private void InitializeSTTTab()
        {
            // Status label
            lblStatus = new Label();
            lblStatus.Text = "Durum: Hazır";
            lblStatus.Location = new Point(20, 20);
            lblStatus.Size = new Size(200, 20);
            lblStatus.Font = new Font("Arial", 10, FontStyle.Bold);
            sttTabPage.Controls.Add(lblStatus);

            // Web Speech API checkbox (UI only)
            chkUseWebSpeech = new CheckBox();
            chkUseWebSpeech.Text = "Web Speech API Kullan (Ücretsiz)";
            chkUseWebSpeech.Location = new Point(360, 18);
            chkUseWebSpeech.Size = new Size(220, 24);
            chkUseWebSpeech.CheckedChanged += (s, e) => { useWebSpeech = chkUseWebSpeech.Checked; };
            sttTabPage.Controls.Add(chkUseWebSpeech);

            // Recognized text
            Label lblRecognized = new Label();
            lblRecognized.Text = "Tanınan Metin:";
            lblRecognized.Location = new Point(20, 50);
            lblRecognized.Size = new Size(100, 20);
            sttTabPage.Controls.Add(lblRecognized);

            txtRecognized = new TextBox();
            txtRecognized.Location = new Point(20, 75);
            txtRecognized.Size = new Size(540, 150);
            txtRecognized.Multiline = true;
            txtRecognized.ScrollBars = ScrollBars.Vertical;
            txtRecognized.ReadOnly = true;
            sttTabPage.Controls.Add(txtRecognized);

            // Control buttons
            btnStartListening = new Button();
            btnStartListening.Text = "Dinlemeyi Başlat";
            btnStartListening.Location = new Point(20, 240);
            btnStartListening.Size = new Size(120, 35);
            btnStartListening.BackColor = Color.LightGreen;
            btnStartListening.Click += BtnStartListening_Click;
            sttTabPage.Controls.Add(btnStartListening);

            btnStopListening = new Button();
            btnStopListening.Text = "Dinlemeyi Durdur";
            btnStopListening.Location = new Point(150, 240);
            btnStopListening.Size = new Size(120, 35);
            btnStopListening.BackColor = Color.LightCoral;
            btnStopListening.Enabled = false;
            btnStopListening.Click += BtnStopListening_Click;
            sttTabPage.Controls.Add(btnStopListening);

            // Speech Recognition Settings button
            Button btnSpeechSettings = new Button();
            btnSpeechSettings.Text = "Konuşma Ayarları";
            btnSpeechSettings.Location = new Point(280, 240);
            btnSpeechSettings.Size = new Size(120, 35);
            btnSpeechSettings.BackColor = Color.LightBlue;
            btnSpeechSettings.Click += BtnSpeechSettings_Click;
            sttTabPage.Controls.Add(btnSpeechSettings);

            // Mic Test button
            btnMicTest = new Button();
            btnMicTest.Text = "Mikrofon Test";
            btnMicTest.Location = new Point(410, 240);
            btnMicTest.Size = new Size(150, 35);
            btnMicTest.BackColor = Color.LightGoldenrodYellow;
            btnMicTest.Click += BtnMicTest_Click;
            sttTabPage.Controls.Add(btnMicTest);

            // Commands list
            Label lblCommands = new Label();
            lblCommands.Text = "Önceki Komutlar:";
            lblCommands.Location = new Point(20, 290);
            lblCommands.Size = new Size(120, 20);
            sttTabPage.Controls.Add(lblCommands);

            lstCommands = new ListBox();
            lstCommands.Location = new Point(20, 315);
            lstCommands.Size = new Size(540, 80);
            sttTabPage.Controls.Add(lstCommands);

            // Hidden WebView for mic test
            webView = new WebView2();
            webView.Location = new Point(560, 10);
            webView.Size = new Size(1, 1);
            webView.Visible = false;
            sttTabPage.Controls.Add(webView);

            // Initialize WebView2 asynchronously
            var _ = InitializeWebViewAsync();
        }

        private void InitializeSpeech()
        {
            try
            {
                // Initialize TTS
                synthesizer = new SpeechSynthesizer();
                synthesizer.SetOutputToDefaultAudioDevice();

                // Load voices
                foreach (InstalledVoice voice in synthesizer.GetInstalledVoices())
                {
                    cmbVoices.Items.Add(voice.VoiceInfo.Name);
                }
                if (cmbVoices.Items.Count > 0)
                    cmbVoices.SelectedIndex = 0;

                // Initialize STT with Vosk offline model
                InitializeVosk();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ses sistemi başlatılırken hata oluştu: {ex.Message}\n\nDetay: {ex.InnerException?.Message}", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async Task InitializeWebViewAsync()
        {
            try
            {
                if (webView == null) return;
                await webView.EnsureCoreWebView2Async(null);

                // Allow message passing and microphone permission
                webView.CoreWebView2.Settings.IsWebMessageEnabled = true;
                webView.CoreWebView2.PermissionRequested += (sender, args) =>
                {
                    if (args.PermissionKind == CoreWebView2PermissionKind.Microphone)
                    {
                        args.State = CoreWebView2PermissionState.Allow;
                    }
                };

                webView.CoreWebView2.DOMContentLoaded += (s, e) => { webViewReady = true; };
                webView.CoreWebView2.WebMessageReceived += OnWebViewMessageReceived;

                // Minimal HTML with mic test script
                webViewHtml = @"<!DOCTYPE html><html><head><meta charset='utf-8'><title>MicTest</title>
<style>body{font-family:sans-serif}</style>
<script>
window.startMicTest = async function(){
  try {
    const stream = await navigator.mediaDevices.getUserMedia({audio:true});
    const AudioCtx = window.AudioContext || window.webkitAudioContext;
    const ctx = new AudioCtx();
    const src = ctx.createMediaStreamSource(stream);
    const analyser = ctx.createAnalyser();
    analyser.fftSize = 2048;
    src.connect(analyser);
    const buf = new Float32Array(analyser.fftSize);
    let frames = 0; let sumRms = 0; const start = Date.now();
    function loop(){
      analyser.getFloatTimeDomainData(buf);
      let rms = 0; for(let i=0;i<buf.length;i++){ rms += buf[i]*buf[i]; }
      rms = Math.sqrt(rms/buf.length);
      sumRms += rms; frames++;
      const db = 20*Math.log10(rms + 1e-7);
      chrome.webview.postMessage({type:'micTest', rms:rms, db:db});
      if(Date.now() - start < 5000){ requestAnimationFrame(loop); }
      else {
        stream.getTracks().forEach(t=>t.stop());
        ctx.close();
        const avg = sumRms/frames;
        chrome.webview.postMessage({type:'micTestComplete', avgRms:avg, avgDb:20*Math.log10(avg + 1e-7), frames:frames, durationMs: Date.now()-start});
      }
    }
    loop();
  } catch (e) {
    chrome.webview.postMessage({type:'micTestError', message: e && e.message ? e.message : String(e)});
  }
};
window.chrome && window.chrome.webview && window.chrome.webview.postMessage({type:'initialized'});
</script></head><body></body></html>";

                webView.NavigateToString(webViewHtml);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"WebView init error: {ex.Message}");
            }
        }

        private void InitializeSpeechRecognition()
        {
            try
            {
                // Check if any speech recognition engines are installed
                var installedRecognizers = SpeechRecognitionEngine.InstalledRecognizers();
                if (installedRecognizers.Count == 0)
                {
                    lblStatus.Text = "Speech Recognition motoru bulunamadı. Windows Speech Recognition'ı etkinleştirin.";
                    lblStatus.ForeColor = Color.Red;
                    btnStartListening.Enabled = false;
                    btnStopListening.Enabled = false;
                    
                    MessageBox.Show(
                        "Windows Speech Recognition motoru bulunamadı!\n\n" +
                        "Çözüm:\n" +
                        "1. Windows Ayarlar > Gizlilik ve güvenlik > Konuşma\n" +
                        "2. 'Çevrimiçi konuşma tanıma'yı açın\n" +
                        "3. Denetim Masası > Konuşma Tanıma > Konuşma tanımayı ayarla\n" +
                        "4. Kurulum tamamlandıktan sonra uygulamayı yeniden başlatın",
                        "Speech Recognition Kurulu Değil",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    return;
                }

                // Try to create speech recognition engine with Turkish culture first
                System.Globalization.CultureInfo turkishCulture = new System.Globalization.CultureInfo("tr-TR");
                
                try
                {
                    recognizer = new SpeechRecognitionEngine(turkishCulture);
                }
                catch
                {
                    // If Turkish is not available, use default (English)
                    recognizer = new SpeechRecognitionEngine();
                }

                // Check if microphone is available
                try
                {
                    recognizer.SetInputToDefaultAudioDevice();
                }
                catch (InvalidOperationException)
                {
                    throw new Exception("Mikrofon bulunamadı veya erişim izni yok. Lütfen mikrofon bağlantısını ve izinleri kontrol edin.");
                }

                // Create comprehensive grammar for Turkish and English
                Choices turkishWords = new Choices();
                turkishWords.Add(new string[] { 
                    "merhaba", "selam", "nasılsın", "nasıl gidiyor", "teşekkürler", "sağol", 
                    "güle güle", "hoşça kal", "evet", "hayır", "tamam", "peki", "anladım",
                    "bir", "iki", "üç", "dört", "beş", "altı", "yedi", "sekiz", "dokuz", "on"
                });

                Choices englishWords = new Choices();
                englishWords.Add(new string[] { 
                    "hello", "hi", "how are you", "thank you", "thanks", "goodbye", "bye",
                    "yes", "no", "okay", "alright", "understood", "one", "two", "three", 
                    "four", "five", "six", "seven", "eight", "nine", "ten"
                });

                // Combine both languages
                Choices allWords = new Choices();
                allWords.Add(turkishWords);
                allWords.Add(englishWords);

                Grammar commandGrammar = new Grammar(new GrammarBuilder(allWords));
                commandGrammar.Name = "Commands";
                recognizer.LoadGrammar(commandGrammar);

                // Load dictation grammar for free speech
                try
                {
                    DictationGrammar dictationGrammar = new DictationGrammar();
                    dictationGrammar.Name = "Dictation";
                    dictationGrammar.SetDictationContext("", null);
                    recognizer.LoadGrammar(dictationGrammar);
                }
                catch (Exception ex)
                {
                    // Dictation might not be available, continue without it
                    Console.WriteLine($"Dictation grammar could not be loaded: {ex.Message}");
                }

                // Set recognition parameters
                recognizer.InitialSilenceTimeout = TimeSpan.FromSeconds(3);
                recognizer.BabbleTimeout = TimeSpan.FromSeconds(2);
                recognizer.EndSilenceTimeout = TimeSpan.FromSeconds(1);
                recognizer.EndSilenceTimeoutAmbiguous = TimeSpan.FromSeconds(1.5);

                // Attach event handlers
                recognizer.SpeechRecognized += Recognizer_SpeechRecognized;
                recognizer.SpeechRecognitionRejected += Recognizer_SpeechRecognitionRejected;
                recognizer.AudioLevelUpdated += Recognizer_AudioLevelUpdated;
                recognizer.RecognizeCompleted += Recognizer_RecognizeCompleted;

                lblStatus.Text = "Durum: Hazır (Mikrofon algılandı)";
                lblStatus.ForeColor = Color.Blue;
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Durum: Speech Recognition Hatası";
                lblStatus.ForeColor = Color.Red;
                btnStartListening.Enabled = false;
                btnStopListening.Enabled = false;
                
                // Show detailed error message with solutions
                string errorMessage = "Windows Speech Recognition başlatılamadı!\n\n";
                errorMessage += $"Hata: {ex.Message}\n\n";
                errorMessage += "Çözüm Adımları:\n";
                errorMessage += "1. Windows Ayarlar > Gizlilik ve güvenlik > Konuşma\n";
                errorMessage += "2. 'Çevrimiçi konuşma tanıma'yı AÇIN\n";
                errorMessage += "3. Denetim Masası > Konuşma Tanıma > Konuşma tanımayı ayarla\n";
                errorMessage += "4. Mikrofon kurulumunu tamamlayın\n";
                errorMessage += "5. Uygulamayı yeniden başlatın\n\n";
                errorMessage += "Alternatif: 'Konuşma Ayarları' butonuna tıklayarak ayarları açabilirsiniz.";
                
                MessageBox.Show(errorMessage, "Speech Recognition Hatası", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        // TTS Event Handlers
        private void BtnSpeak_Click(object sender, EventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(txtToSpeak.Text))
            {
                synthesizer.SpeakAsync(txtToSpeak.Text);
            }
        }

        private void BtnPause_Click(object sender, EventArgs e)
        {
            synthesizer.Pause();
        }

        private void BtnResume_Click(object sender, EventArgs e)
        {
            synthesizer.Resume();
        }

        private void BtnStop_Click(object sender, EventArgs e)
        {
            synthesizer.SpeakAsyncCancelAll();
        }

        private void CmbVoices_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (cmbVoices.SelectedItem != null)
            {
                synthesizer.SelectVoice(cmbVoices.SelectedItem.ToString());
            }
        }

        private void TrackVolume_ValueChanged(object sender, EventArgs e)
        {
            synthesizer.Volume = trackVolume.Value;
            lblVolumeValue.Text = trackVolume.Value.ToString();
        }

        private void TrackRate_ValueChanged(object sender, EventArgs e)
        {
            synthesizer.Rate = trackRate.Value;
            lblRateValue.Text = trackRate.Value.ToString();
        }

        // STT Event Handlers
        private void BtnStartListening_Click(object sender, EventArgs e)
        {
            try
            {
                if (waveIn == null || voskRecognizer == null)
                {
                    MessageBox.Show("Vosk tanıma sistemi başlatılamadı. Model yolunu kontrol edin.", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                waveIn.StartRecording();
                isListening = true;
                lblStatus.Text = "Durum: Dinliyor... (Vosk) 🎤";
                lblStatus.ForeColor = Color.Green;
                btnStartListening.Enabled = false;
                btnStopListening.Enabled = true;
                txtRecognized.AppendText($"{DateTime.Now:HH:mm:ss}: Dinleme başladı (Vosk). Konuşmaya başlayabilirsiniz...\r\n");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Dinleme başlatılırken hata oluştu: {ex.Message}", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
                lblStatus.Text = "Durum: Hata";
                lblStatus.ForeColor = Color.Red;
            }
        }

        private void BtnStopListening_Click(object sender, EventArgs e)
        {
            try
            {
                if (waveIn != null && isListening)
                {
                    waveIn.StopRecording();
                }
                isListening = false;
                lblStatus.Text = "Durum: Durduruldu ⏹️";
                lblStatus.ForeColor = Color.Red;
                btnStartListening.Enabled = true;
                btnStopListening.Enabled = false;
                txtRecognized.AppendText($"{DateTime.Now:HH:mm:ss}: Dinleme durduruldu.\r\n");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Dinleme durdurulurken hata oluştu: {ex.Message}", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        // Mic Test button click handler
        private async void BtnMicTest_Click(object sender, EventArgs e)
        {
            try
            {
                lblStatus.Text = "Mikrofon Test: Başlatılıyor...";
                lblStatus.ForeColor = Color.DarkOrange;

                if (webView == null)
                {
                    MessageBox.Show("WebView2 başlatılamadı.", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                if (webView.CoreWebView2 == null)
                {
                    await webView.EnsureCoreWebView2Async(null);
                    webView.CoreWebView2.Settings.IsWebMessageEnabled = true;
                    webView.CoreWebView2.PermissionRequested += (s, args) =>
                    {
                        if (args.PermissionKind == CoreWebView2PermissionKind.Microphone)
                        {
                            args.State = CoreWebView2PermissionState.Allow;
                        }
                    };
                    webView.CoreWebView2.WebMessageReceived += OnWebViewMessageReceived;
                }

                if (!webViewReady)
                {
                    webView.NavigateToString(string.IsNullOrWhiteSpace(webViewHtml) ? "<!DOCTYPE html><html><head><meta charset='utf-8'></head><body></body></html>" : webViewHtml);
                    await Task.Delay(200);
                    webViewReady = true;
                }

                try
                {
                    await webView.CoreWebView2.ExecuteScriptAsync("window.startMicTest && window.startMicTest()");
                }
                catch
                {
                    var js = @"(async function(){
  try {
    const stream = await navigator.mediaDevices.getUserMedia({audio:true});
    const AudioCtx = window.AudioContext || window.webkitAudioContext;
    const ctx = new AudioCtx();
    const src = ctx.createMediaStreamSource(stream);
    const analyser = ctx.createAnalyser();
    analyser.fftSize = 2048;
    src.connect(analyser);
    const buf = new Float32Array(analyser.fftSize);
    let frames = 0; let sumRms = 0; const start = Date.now();
    function loop(){
      analyser.getFloatTimeDomainData(buf);
      let rms = 0; for(let i=0;i<buf.length;i++){ rms += buf[i]*buf[i]; }
      rms = Math.sqrt(rms/buf.length);
      sumRms += rms; frames++;
      const db = 20*Math.log10(rms + 1e-7);
      chrome.webview.postMessage({type:'micTest', rms:rms, db:db});
      if(Date.now() - start < 5000){ requestAnimationFrame(loop); }
      else {
        stream.getTracks().forEach(t=>t.stop());
        ctx.close();
        const avg = sumRms/frames;
        chrome.webview.postMessage({type:'micTestComplete', avgRms:avg, avgDb:20*Math.log10(avg + 1e-7), frames:frames, durationMs: Date.now()-start});
      }
    }
    loop();
  } catch (e) {
    chrome.webview.postMessage({type:'micTestError', message: e && e.message ? e.message : String(e)});
  }
})()";
                    await webView.CoreWebView2.ExecuteScriptAsync(js);
                }
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Mikrofon Test: Hata";
                lblStatus.ForeColor = Color.Red;
                MessageBox.Show("Mikrofon testini başlatırken hata oluştu:\n\n" + ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        // --- Vosk initialization & audio capture ---
        private void InitializeVosk()
        {
            try
            {
                Vosk.Vosk.SetLogLevel(0);
                string? modelPath = FindVoskModelPath();
                if (modelPath == null)
                {
                    lblStatus.Text = "Durum: Vosk modeli bulunamadı";
                    lblStatus.ForeColor = Color.Red;
                    btnStartListening.Enabled = false;
                    btnStopListening.Enabled = false;
                    MessageBox.Show(
                        "Vosk modeli bulunamadı. 'vosk-model-tr' klasörünün proje dizininde veya çıktı dizininde olduğundan emin olun.",
                        "Model Bulunamadı",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    return;
                }
                voskModel = new Model(modelPath);
                voskRecognizer = new VoskRecognizer(voskModel, 16000.0f);
                voskRecognizer.SetMaxAlternatives(0);
                voskRecognizer.SetWords(true);
                waveIn = new WaveInEvent();
                waveIn.WaveFormat = new WaveFormat(16000, 1);
                waveIn.DataAvailable += WaveIn_DataAvailable;
                waveIn.RecordingStopped += WaveIn_RecordingStopped;
                lblStatus.Text = "Durum: Hazır (Vosk)";
                lblStatus.ForeColor = Color.Blue;
                btnStartListening.Enabled = true;
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Durum: Vosk başlatma hatası";
                lblStatus.ForeColor = Color.Red;
                btnStartListening.Enabled = false;
                btnStopListening.Enabled = false;
                MessageBox.Show($"Vosk başlatılırken hata: {ex.Message}", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        private string? FindVoskModelPath()
        {
            var candidates = new[]
            {
                Path.Combine(AppContext.BaseDirectory, "vosk-model-tr"),
                Path.Combine(Environment.CurrentDirectory, "vosk-model-tr"),
                Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "vosk-model-tr"),
            };
            foreach (var c in candidates)
            {
                try { if (Directory.Exists(c)) return Path.GetFullPath(c); } catch { }
            }
            return null;
        }
        private void WaveIn_DataAvailable(object? sender, WaveInEventArgs a)
        {
            try
            {
                if (voskRecognizer == null) return;
                bool isFinal = voskRecognizer.AcceptWaveform(a.Buffer, a.BytesRecorded);
                string json = isFinal ? voskRecognizer.Result() : voskRecognizer.PartialResult();
                if (!string.IsNullOrEmpty(json))
                {
                    using var doc = JsonDocument.Parse(json);
                    string field = isFinal ? "text" : "partial";
                    if (doc.RootElement.TryGetProperty(field, out var el))
                    {
                        var text = el.GetString();
                        if (!string.IsNullOrWhiteSpace(text))
                        {
                            this.Invoke(new Action(() =>
                            {
                                if (isFinal)
                                {
                                    txtRecognized.AppendText($"{DateTime.Now:HH:mm:ss}: {text}\r\n");
                                    if (!string.IsNullOrWhiteSpace(text))
                                        lstCommands.Items.Insert(0, text);
                                }
                                else
                                {
                                    lblStatus.Text = $"Durum: Dinliyor... (Vosk) {text}";
                                    lblStatus.ForeColor = Color.Green;
                                }
                            }));
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Vosk data error: {ex.Message}");
            }
        }
        private void WaveIn_RecordingStopped(object? sender, StoppedEventArgs e)
        {
            try
            {
                if (voskRecognizer != null)
                {
                    string final = voskRecognizer.FinalResult();
                    if (!string.IsNullOrEmpty(final))
                    {
                        using var doc = JsonDocument.Parse(final);
                        if (doc.RootElement.TryGetProperty("text", out var el))
                        {
                            var text = el.GetString();
                            if (!string.IsNullOrWhiteSpace(text))
                            {
                                this.Invoke(new Action(() =>
                                {
                                    txtRecognized.AppendText($"{DateTime.Now:HH:mm:ss}: {text}\r\n");
                                    lstCommands.Items.Insert(0, text);
                                }));
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Vosk final error: {ex.Message}");
            }
        }
        private void OnWebViewMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            try
            {
                var json = e.WebMessageAsJson;
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                var type = root.TryGetProperty("type", out var t) ? t.GetString() : string.Empty;

                if (type == "micTest")
                {
                    double rms = root.TryGetProperty("rms", out var rp) ? rp.GetDouble() : 0;
                    double db = root.TryGetProperty("db", out var dp) ? dp.GetDouble() : -120;
                    string indicator = db > -20 ? "🔊" : db > -40 ? "🔉" : "🔈";
                    this.Invoke(new Action(() =>
                    {
                        lblStatus.Text = $"Mikrofon Test: {indicator} RMS {rms:F3} | dB {db:F1}";
                        lblStatus.ForeColor = Color.DarkOrange;
                    }));
                }
                else if (type == "micTestComplete")
                {
                    double avgRms = root.TryGetProperty("avgRms", out var ap) ? ap.GetDouble() : 0;
                    double avgDb = root.TryGetProperty("avgDb", out var adp) ? adp.GetDouble() : -120;
                    int frames = root.TryGetProperty("frames", out var fp) ? fp.GetInt32() : 0;
                    int durationMs = root.TryGetProperty("durationMs", out var dp2) ? dp2.GetInt32() : 0;
                    this.Invoke(new Action(() =>
                    {
                        lblStatus.Text = $"Mikrofon Test: Tamamlandı ✅ (RMS {avgRms:F3}, dB {avgDb:F1})";
                        lblStatus.ForeColor = Color.Green;
                        MessageBox.Show($"Mikrofon testi tamamlandı!\n\nOrtalama RMS: {avgRms:F3}\nOrtalama dB: {avgDb:F1}\nÖrnek sayısı: {frames}\nSüre: {durationMs} ms", "Mikrofon Testi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }));
                }
                else if (type == "micTestError")
                {
                    string msg = root.TryGetProperty("message", out var mp) ? mp.GetString() : "Bilinmeyen hata";
                    this.Invoke(new Action(() =>
                    {
                        lblStatus.Text = "Mikrofon Test: Hata";
                        lblStatus.ForeColor = Color.Red;
                        MessageBox.Show(
                            "Mikrofon testi sırasında hata oluştu:\n\n" + msg +
                            "\n\nÇözüm önerileri:\n- Windows Ayarlar > Gizlilik ve güvenlik > Mikrofon: Uygulamalara izin verin\n- Başka bir uygulama mikrofonu kullanıyorsa kapatın\n- WebView2 kullanıcı verisini temizleyip yeniden deneyin",
                            "Mikrofon Hatası",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Error);
                    }));
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"WebMessage parse error: {ex.Message}");
            }
        }

        private void Recognizer_SpeechRecognized(object sender, SpeechRecognizedEventArgs e)
        {
            try
            {
                if (e.Result.Confidence > 0.3) // Lower threshold for better recognition
                {
                    string recognizedText = e.Result.Text;
                    string confidenceText = $"({e.Result.Confidence:P0})";
                    
                    // Use Invoke to update UI from background thread
                    this.Invoke(new Action(() =>
                    {
                        txtRecognized.AppendText($"{DateTime.Now:HH:mm:ss}: {recognizedText} {confidenceText}\r\n");
                        lstCommands.Items.Add($"{DateTime.Now:HH:mm:ss} - {recognizedText} {confidenceText}");
                        
                        // Auto scroll to bottom
                        txtRecognized.SelectionStart = txtRecognized.Text.Length;
                        txtRecognized.ScrollToCaret();
                        
                        if (lstCommands.Items.Count > 0)
                            lstCommands.SelectedIndex = lstCommands.Items.Count - 1;
                    }));
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Speech recognition error: {ex.Message}");
            }
        }

        private void Recognizer_SpeechRecognitionRejected(object sender, SpeechRecognitionRejectedEventArgs e)
        {
            try
            {
                // Show rejected speech for debugging
                this.Invoke(new Action(() =>
                {
                    txtRecognized.AppendText($"{DateTime.Now:HH:mm:ss}: [Anlaşılamadı - Güven: {e.Result.Confidence:P0}]\r\n");
                }));
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Speech rejection error: {ex.Message}");
            }
        }

        private void Recognizer_AudioLevelUpdated(object sender, AudioLevelUpdatedEventArgs e)
        {
            // Update status with audio level indicator
            try
            {
                if (isListening)
                {
                    string audioIndicator = e.AudioLevel > 10 ? "🔊" : e.AudioLevel > 5 ? "🔉" : "🔈";
                    this.Invoke(new Action(() =>
                    {
                        lblStatus.Text = $"Durum: Dinliyor... {audioIndicator} ({e.AudioLevel})";
                    }));
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Audio level update error: {ex.Message}");
            }
        }

        private void Recognizer_RecognizeCompleted(object sender, RecognizeCompletedEventArgs e)
        {
            try
            {
                if (e.Error != null)
                {
                    this.Invoke(new Action(() =>
                    {
                        txtRecognized.AppendText($"{DateTime.Now:HH:mm:ss}: Hata - {e.Error.Message}\r\n");
                        lblStatus.Text = "Durum: Hata Oluştu";
                        lblStatus.ForeColor = Color.Red;
                        btnStartListening.Enabled = true;
                        btnStopListening.Enabled = false;
                        isListening = false;
                    }));
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Recognition completed error: {ex.Message}");
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            try
            {
                if (synthesizer != null)
                {
                    synthesizer.SpeakAsyncCancelAll();
                    synthesizer.Dispose();
                }

                if (recognizer != null && isListening)
                {
                    recognizer.RecognizeAsyncStop();
                    recognizer.Dispose();
                }
                // Stop Vosk/NAudio
                try { waveIn?.StopRecording(); } catch {}
                waveIn?.Dispose();
                voskRecognizer?.Dispose();
                voskModel?.Dispose();
            }
            catch (Exception ex)
            {
                // Log error but don't prevent closing
                Console.WriteLine($"Error during cleanup: {ex.Message}");
            }
            base.OnFormClosing(e);
        }

        private void BtnSpeechSettings_Click(object sender, EventArgs e)
        {
            try
            {
                // Try to open Windows Speech Recognition settings
                Process.Start("ms-settings:speech");
            }
            catch
            {
                try
                {
                    // Fallback: Open Control Panel Speech Recognition
                    Process.Start("control", "sapi.cpl");
                }
                catch
                {
                    MessageBox.Show(
                        "Konuşma ayarları otomatik olarak açılamadı.\n\n" +
                        "Manuel olarak açmak için:\n" +
                        "1. Windows Ayarlar > Gizlilik ve güvenlik > Konuşma\n" +
                        "2. Denetim Masası > Konuşma Tanıma\n" +
                        "3. 'Konuşma tanımayı ayarla' seçeneğini kullanın",
                        "Bilgi",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
            }
        }
    }
}