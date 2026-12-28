using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using System.Windows.Automation;

namespace LinguaTray;

internal sealed class MainForm : Form
{
    private const int MaxInputLength = 5000;
    private readonly string _windowTitle;
    private readonly SettingsStore _store = new();
    private readonly TranslationService _translationService = new();
    private readonly TextBox _input = new();
    private readonly ChoiceSelector _direction = new();
    private readonly Panel _header = new();
    private readonly Label _logo = new();
    private readonly Label _title = new();
    private readonly Label _subtitle = new();
    private readonly Button _settingsButton = new();
    private readonly Panel _content = new();
    private readonly Panel _inputCard = new();
    private readonly Panel _inputSurface = new();
    private readonly Label _directionLabel = new();
    private readonly Label _inputPlaceholder = new();
    private readonly Label _inputHint = new();
    private readonly Label _resultsHeading = new();
    private readonly Button _edgeSearch = new();
    private readonly Button _translateButton = new();
    private readonly Panel _results = new();
    private readonly List<ResultCard> _resultCards = new();
    private readonly Icon _appIcon;
    private readonly NotifyIcon _trayIcon;
    private readonly ContextMenuStrip _trayMenu = new();
    private readonly ToolStripMenuItem _startupMenuItem;
    private readonly ToolStripMenuItem _selectionMenuItem;
    private readonly System.Windows.Forms.Timer _selectionTimer = new() { Interval = 180 };
    private readonly System.Windows.Forms.Timer _clipboardTimer = new() { Interval = 140 };
    private AppSettings _settings;
    private ProviderSecrets _secrets;
    private SelectionMonitor? _selectionMonitor;
    private SelectionBubble? _bubble;
    private Point _pendingMousePoint;
    private Point _pendingClipboardPoint;
    private string _lastSelection = "";
    private CancellationTokenSource? _translationCancellation;
    private Label? _emptyResult;
    private bool _allowExit;
    private bool _hotKeyRegistered;
    private string? _registeredHotKey;
    private string _activeOriginalText = "";
    private bool _layingOutResults;

    internal MainForm(string windowTitle)
    {
        _windowTitle = windowTitle;
        _settings = _store.LoadSettings();
        _secrets = _store.LoadSecrets();
        AppTheme.SetMode(_settings.Theme);
        Text = _windowTitle;
        Name = "LinguaTrayMain";
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = false;
        MinimizeBox = false;
        KeyPreview = true;
        ClientSize = new Size(388, 420);
        MinimumSize = new Size(372, 380);
        Font = AppTheme.CreateFont(9F);
        BackColor = AppTheme.Canvas;
        ForeColor = AppTheme.Text;
        Opacity = 0;

        BuildTranslatorUi();
        _appIcon = LoadAppIcon();

        var openItem = new ToolStripMenuItem("打开翻译窗口");
        openItem.Click += (_, _) => OpenTranslator();
        var settingsItem = new ToolStripMenuItem("设置");
        settingsItem.Click += (_, _) => OpenSettings();
        _startupMenuItem = new ToolStripMenuItem("登录 Windows 后启动", null, (_, _) => ToggleStartup())
        {
            Checked = _settings.StartWithWindows,
            CheckOnClick = false
        };
        _selectionMenuItem = new ToolStripMenuItem("选词时显示小图标", null, (_, _) => ToggleSelectionButton())
        {
            Checked = _settings.ShowSelectionButton,
            CheckOnClick = false
        };
        var exitItem = new ToolStripMenuItem("退出");
        exitItem.Click += (_, _) => ExitApplication();
        _trayMenu.Items.AddRange([openItem, new ToolStripSeparator(), _startupMenuItem, _selectionMenuItem,
            new ToolStripSeparator(), settingsItem, exitItem]);

        _trayIcon = new NotifyIcon
        {
            Icon = _appIcon,
            Text = "简译：中英翻译助手",
            ContextMenuStrip = _trayMenu,
            Visible = true
        };
        _trayIcon.MouseClick += (_, args) =>
        {
            if (args.Button == MouseButtons.Left) OpenTranslator();
        };

        _selectionTimer.Tick += (_, _) =>
        {
            _selectionTimer.Stop();
            TryShowSelectionBubble(_pendingMousePoint);
        };
        _clipboardTimer.Tick += (_, _) =>
        {
            _clipboardTimer.Stop();
            TryShowCopiedTextBubble(_pendingClipboardPoint);
        };
        Shown += (_, _) =>
        {
            Hide();
            if (Environment.GetCommandLineArgs().Any(argument => argument.Equals("--show", StringComparison.OrdinalIgnoreCase)))
                OpenTranslator();
        };
        FormClosing += OnFormClosing;
        KeyDown += (_, eventArgs) =>
        {
            if (eventArgs.KeyCode == Keys.Escape)
            {
                HideTranslator();
                eventArgs.Handled = true;
                eventArgs.SuppressKeyPress = true;
            }
        };

        _ = Handle;
        ApplyHotKey(showError: false);
        ApplyStartupRegistration();
        ApplySelectionMonitoring();
    }

    private void BuildTranslatorUi()
    {
        _header.Dock = DockStyle.Top;
        _header.Height = 52;
        _logo.Text = "A文";
        _logo.TextAlign = ContentAlignment.MiddleCenter;
        _logo.Size = new Size(34, 32);
        _logo.Location = new Point(16, 10);
        _logo.Font = AppTheme.CreateFont(9F, FontStyle.Bold);
        _title.Text = "简译";
        _title.AutoSize = true;
        _title.Font = AppTheme.CreateFont(10.5F, FontStyle.Bold);
        _title.Location = new Point(60, 8);
        _subtitle.Text = "中英翻译";
        _subtitle.AutoSize = true;
        _subtitle.Font = AppTheme.CreateFont(8F);
        _subtitle.Location = new Point(60, 28);
        _settingsButton.Text = "设置";
        _settingsButton.Width = 52;
        _settingsButton.Height = 30;
        _settingsButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _settingsButton.Top = 11;
        _settingsButton.TabStop = false;
        AppTheme.StyleButton(_settingsButton);
        _settingsButton.Click += (_, _) => OpenSettings();
        _header.Resize += (_, _) => _settingsButton.Left = _header.ClientSize.Width - _settingsButton.Width - 14;
        _header.Controls.Add(_logo);
        _header.Controls.Add(_title);
        _header.Controls.Add(_subtitle);
        _header.Controls.Add(_settingsButton);

        _content.Dock = DockStyle.Fill;
        _content.BackColor = AppTheme.Canvas;

        _directionLabel.Text = "方向";
        _directionLabel.AutoSize = true;
        _directionLabel.ForeColor = AppTheme.SecondaryText;
        _directionLabel.Location = new Point(16, 10);
        _direction.SetItems("自动识别", "English → 中文", "中文 → English");
        _direction.SelectedIndex = 0;
        _direction.Size = new Size(160, 30);
        _direction.Location = new Point(66, 2);

        _input.Multiline = true;
        _input.AcceptsReturn = true;
        _input.ScrollBars = ScrollBars.None;
        _input.MaxLength = MaxInputLength;
        _input.Font = AppTheme.CreateFont(10F);
        _input.BackColor = AppTheme.Surface;
        _input.ForeColor = AppTheme.Text;
        _input.BorderStyle = BorderStyle.None;
        _input.Location = new Point(12, 10);
        _input.Size = new Size(200, 42);
        _input.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        _input.TextChanged += (_, _) =>
        {
            _inputPlaceholder.Visible = _input.Text.Length == 0;
            UpdateInputSize();
            LayoutMainContent();
        };

        _inputPlaceholder.Text = "输入或粘贴要翻译的内容";
        _inputPlaceholder.AutoSize = true;
        _inputPlaceholder.Location = new Point(12, 12);
        _inputPlaceholder.Font = AppTheme.CreateFont(9.5F);
        _inputPlaceholder.ForeColor = AppTheme.SecondaryText;
        _inputPlaceholder.Cursor = Cursors.IBeam;
        _inputPlaceholder.Click += (_, _) => _input.Focus();

        _inputHint.Text = "Ctrl + Enter 翻译";
        _inputHint.AutoSize = true;
        _inputHint.Font = AppTheme.CreateFont(8F);
        _inputHint.ForeColor = AppTheme.SecondaryText;
        _translateButton.Text = "翻译";
        _translateButton.Size = new Size(84, 29);
        _translateButton.TabStop = false;
        AppTheme.StyleButton(_translateButton, primary: true);
        _translateButton.Click += async (_, _) => await TranslateCurrentAsync();
        _input.KeyDown += async (_, eventArgs) =>
        {
            if (eventArgs.Control && eventArgs.KeyCode == Keys.Enter)
            {
                eventArgs.SuppressKeyPress = true;
                await TranslateCurrentAsync();
            }
        };

        _inputSurface.Dock = DockStyle.Fill;
        _inputSurface.BackColor = AppTheme.Surface;
        _inputSurface.Controls.Add(_input);
        _inputSurface.Controls.Add(_inputPlaceholder);
        _inputSurface.Controls.Add(_inputHint);
        _inputSurface.Controls.Add(_translateButton);
        _inputPlaceholder.BringToFront();
        _inputPlaceholder.Visible = _input.Text.Length == 0;
        _inputSurface.Resize += (_, _) => LayoutInputCard();
        _inputCard.BackColor = AppTheme.Border;
        _inputCard.Padding = new Padding(1);
        _inputCard.Controls.Add(_inputSurface);

        _resultsHeading.Text = "翻译结果";
        _resultsHeading.AutoSize = true;
        _resultsHeading.Font = AppTheme.CreateFont(9.5F, FontStyle.Bold);
        _resultsHeading.ForeColor = AppTheme.Text;
        _results.AutoScroll = true;
        _results.BackColor = AppTheme.Canvas;
        _results.Resize += (_, _) => LayoutResultCards();
        _edgeSearch.Text = "用 Edge 搜索原文  ↗";
        _edgeSearch.Size = new Size(152, 24);
        _edgeSearch.FlatStyle = FlatStyle.Flat;
        _edgeSearch.UseVisualStyleBackColor = false;
        _edgeSearch.FlatAppearance.BorderSize = 0;
        _edgeSearch.FlatAppearance.MouseOverBackColor = AppTheme.PrimaryTint;
        _edgeSearch.FlatAppearance.MouseDownBackColor = AppTheme.SoftSurface;
        _edgeSearch.Font = AppTheme.CreateFont(8.5F);
        _edgeSearch.TextAlign = ContentAlignment.MiddleLeft;
        _edgeSearch.Cursor = Cursors.Hand;
        _edgeSearch.Enabled = false;
        _edgeSearch.Visible = false;
        _edgeSearch.Click += (_, _) => SearchWithEdge(_activeOriginalText);
        _results.Controls.Add(_edgeSearch);

        _content.Controls.Add(_directionLabel);
        _content.Controls.Add(_direction);
        _content.Controls.Add(_inputCard);
        _content.Controls.Add(_resultsHeading);
        _content.Controls.Add(_results);
        _content.Resize += (_, _) => LayoutMainContent();
        Controls.Add(_content);
        Controls.Add(_header);

        SetEmptyResult("输入文字，或在其他程序中选中文字后点击浮标翻译。");
        ApplyTheme();
        UpdateInputSize();
        LayoutMainContent();
    }

    private static Icon LoadAppIcon()
    {
        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "LinguaTray.ico");
        return File.Exists(iconPath) ? new Icon(iconPath) : (Icon)SystemIcons.Application.Clone();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        AppTheme.ApplyTitleBar(Handle);
    }

    private void LayoutMainContent()
    {
        if (_content.IsDisposed || _content.ClientSize.Width == 0) return;

        var left = 16;
        var width = Math.Max(260, _content.ClientSize.Width - 32);
        _directionLabel.Location = new Point(left, 10);
        _direction.Location = new Point(left + 52, 2);
        _direction.Width = Math.Min(160, width - 52);

        _inputCard.Location = new Point(left, 42);
        _inputCard.Width = width;
        LayoutInputCard();

        var headingTop = _inputCard.Bottom + 13;
        _resultsHeading.Location = new Point(left, headingTop);
        _results.Location = new Point(left, headingTop + 24);
        _results.Width = width;
        _results.Height = Math.Max(72, _content.ClientSize.Height - _results.Top - 12);
        if (_emptyResult is not null)
            _emptyResult.MaximumSize = new Size(Math.Max(220, width - 16), 0);
        LayoutResultCards();
    }

    private void UpdateInputSize()
    {
        const int maximumHeight = 108;
        var text = _input.Text.Length == 0 ? "Ag" : _input.Text;
        var textWidth = Math.Max(120, _inputSurface.ClientSize.Width - 24);
        var measured = TextRenderer.MeasureText(text, _input.Font, new Size(textWidth, 2000),
            TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix);
        var wantedHeight = measured.Height + 8;
        var nextHeight = Math.Clamp(wantedHeight, 42, maximumHeight);
        _input.ScrollBars = wantedHeight > maximumHeight ? ScrollBars.Vertical : ScrollBars.None;
        if (_input.Height != nextHeight) _input.Height = nextHeight;
        LayoutInputCard();
    }

    private void LayoutInputCard()
    {
        if (_inputSurface.ClientSize.Width == 0) return;

        _input.Width = Math.Max(140, _inputSurface.ClientSize.Width - 24);
        _inputHint.Location = new Point(12, _input.Bottom + 8);
        _translateButton.Location = new Point(_inputSurface.ClientSize.Width - _translateButton.Width - 12, _input.Bottom + 4);
        _inputCard.Height = _input.Bottom + 4 + _translateButton.Height + 11 + 2;
    }

    private async Task TranslateCurrentAsync(string? selectedText = null)
    {
        if (selectedText is not null)
        {
            _input.Text = selectedText;
            _direction.SelectedIndex = 0;
        }

        var text = _input.Text.Trim();
        if (text.Length == 0)
        {
            _input.Focus();
            return;
        }

        if (text.Length > MaxInputLength)
        {
            MessageBox.Show(this, $"单次最多翻译 {MaxInputLength} 个字符。", "简译", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        _translationCancellation?.Cancel();
        _translationCancellation?.Dispose();
        _translationCancellation = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var cancellationToken = _translationCancellation.Token;
        var direction = _direction.SelectedIndex switch
        {
            1 => TranslationDirection.EnglishToChinese,
            2 => TranslationDirection.ChineseToEnglish,
            _ => TranslationDirection.Auto
        };
        var chineseToEnglish = LanguageDetector.IsChineseToEnglish(text, direction);
        var enabledProviders = ProviderCatalog.All.Where(provider => _settings.IsProviderEnabled(provider.Id)).ToArray();
        ClearResults();

        if (enabledProviders.Length == 0)
        {
            SetEmptyResult("请在设置中启用至少一个翻译来源。");
            return;
        }

        var cards = enabledProviders.ToDictionary(provider => provider.Id, provider => CreateResultCard(provider.Name), StringComparer.OrdinalIgnoreCase);
        _activeOriginalText = text;
        foreach (var card in cards.Values)
        {
            _resultCards.Add(card);
            _results.Controls.Add(card);
        }
        LayoutResultCards(resetScroll: true);

        var tasks = enabledProviders.Select(async provider =>
        {
            var card = cards[provider.Id];
            var missing = TranslationService.MissingCredentialMessage(provider.Id, _secrets);
            if (missing.Length > 0)
            {
                card.SetResult(missing, isError: true);
                return;
            }

            try
            {
                var result = await _translationService.TranslateAsync(provider.Id, text, chineseToEnglish, _secrets, cancellationToken);
                card.SetResult(result, isError: false);
            }
            catch (OperationCanceledException)
            {
                card.SetResult("请求已取消或超时。", isError: true);
            }
            catch (Exception exception)
            {
                card.SetResult(exception.Message, isError: true);
            }
        });

        await Task.WhenAll(tasks);
    }

    private ResultCard CreateResultCard(string providerName)
    {
        var card = new ResultCard(providerName, Math.Max(220, _results.ClientSize.Width - 12))
        {
            Margin = new Padding(0, 0, 0, 9)
        };
        card.SizeChanged += (_, _) => LayoutResultCards();
        card.CopyRequested += text =>
        {
            if (text.Length == 0) return;
            try { Clipboard.SetText(text); }
            catch (ExternalException) { }
        };
        return card;
    }

    private void SearchWithEdge(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return;

        var url = BuildEdgeSearchUrl(query);
        var edgePath = FindEdgeExecutable();
        var startInfo = edgePath is not null
            ? new ProcessStartInfo(edgePath, $"--new-tab \"{url}\"")
            : new ProcessStartInfo($"microsoft-edge:{url}");
        startInfo.UseShellExecute = true;

        try
        {
            Process.Start(startInfo);
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or ArgumentException)
        {
            MessageBox.Show(this, "无法打开 Microsoft Edge：" + exception.Message, "简译", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static string BuildEdgeSearchUrl(string query) =>
        $"https://www.bing.com/search?q={Uri.EscapeDataString(query.Trim())}";

    private static string? FindEdgeExecutable()
    {
        var installDirectories = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
        };

        return installDirectories
            .Where(directory => !string.IsNullOrWhiteSpace(directory))
            .Select(directory => Path.Combine(directory, "Microsoft", "Edge", "Application", "msedge.exe"))
            .FirstOrDefault(File.Exists);
    }

    private void SetEmptyResult(string message)
    {
        ClearResults();
        _emptyResult = new Label
        {
            Text = message,
            AutoSize = true,
            MaximumSize = new Size(Math.Max(220, _results.ClientSize.Width - 16), 0),
            ForeColor = AppTheme.SecondaryText,
            Font = AppTheme.CreateFont(9F),
            Location = new Point(8, 12)
        };
        _results.Controls.Add(_emptyResult);
    }

    private void ClearResults()
    {
        foreach (Control child in _results.Controls.Cast<Control>().Where(child => child != _edgeSearch).ToArray())
            child.Dispose();
        _results.Controls.Clear();
        _results.Controls.Add(_edgeSearch);
        _resultCards.Clear();
        _emptyResult = null;
        _activeOriginalText = "";
        _edgeSearch.Visible = false;
        _edgeSearch.Enabled = false;
        _results.AutoScrollPosition = Point.Empty;
        _results.AutoScrollMinSize = Size.Empty;
    }

    private void LayoutResultCards(bool resetScroll = false)
    {
        if (_layingOutResults) return;
        _layingOutResults = true;
        _results.SuspendLayout();
        try
        {
            if (resetScroll) _results.AutoScrollPosition = Point.Empty;
            var width = Math.Max(220, _results.ClientSize.Width - (SystemInformation.VerticalScrollBarWidth + 8));
            var top = 8;
            foreach (var card in _resultCards)
            {
                card.Width = width;
                card.Location = new Point(4, top);
                top += card.Height + 9;
            }

            if (_resultCards.Count > 0) top -= 9;
            _edgeSearch.Visible = _resultCards.Count > 0;
            _edgeSearch.Enabled = _activeOriginalText.Length > 0;
            if (_edgeSearch.Visible)
            {
                _edgeSearch.Location = new Point(4, top + 1);
                top += _edgeSearch.Height + 5;
            }
            _results.AutoScrollMinSize = new Size(0, top);
        }
        finally
        {
            _results.ResumeLayout(performLayout: true);
            _layingOutResults = false;
        }
    }

    private void OpenTranslator()
    {
        _bubble?.Hide();
        WindowState = FormWindowState.Normal;
        ShowInTaskbar = false;
        Opacity = 1;
        var active = Screen.FromPoint(Cursor.Position).WorkingArea;
        Location = new Point(Math.Max(active.Left, active.Right - Width - 18), Math.Max(active.Top, active.Bottom - Height - 18));
        Show();
        Activate();
        _input.Focus();
        _input.SelectAll();
    }

    private void HideTranslator()
    {
        _bubble?.Hide();
        Hide();
    }

    private void OpenSettings()
    {
        var saved = false;
        using var form = new SettingsForm(_settings, _secrets, (settings, secrets) =>
        {
            _store.Save(settings, secrets);
            _settings = settings;
            _secrets = secrets;
            AppTheme.SetMode(_settings.Theme);
            ApplyTheme();
            saved = true;
        });
        form.ShowDialog(this);
        if (!saved) return;

        _startupMenuItem.Checked = _settings.StartWithWindows;
        _selectionMenuItem.Checked = _settings.ShowSelectionButton;
        ApplyStartupRegistration();
        ApplyHotKey(showError: true);
        ApplySelectionMonitoring();
    }

    private void ApplyTheme()
    {
        BackColor = AppTheme.Canvas;
        ForeColor = AppTheme.Text;
        _header.BackColor = AppTheme.Canvas;
        _logo.BackColor = AppTheme.Primary;
        _logo.ForeColor = Color.White;
        _title.ForeColor = AppTheme.Text;
        _subtitle.ForeColor = AppTheme.SecondaryText;
        AppTheme.StyleButton(_settingsButton);
        _content.BackColor = AppTheme.Canvas;
        _directionLabel.ForeColor = AppTheme.SecondaryText;
        _direction.ApplyTheme();
        _inputCard.BackColor = AppTheme.Border;
        _inputSurface.BackColor = AppTheme.Surface;
        _input.BackColor = AppTheme.Surface;
        _input.ForeColor = AppTheme.Text;
        _inputPlaceholder.ForeColor = AppTheme.SecondaryText;
        _inputHint.ForeColor = AppTheme.SecondaryText;
        AppTheme.StyleButton(_translateButton, primary: true);
        _resultsHeading.ForeColor = AppTheme.Text;
        _results.BackColor = AppTheme.Canvas;
        _edgeSearch.BackColor = AppTheme.Canvas;
        _edgeSearch.ForeColor = AppTheme.Primary;
        _edgeSearch.FlatAppearance.MouseOverBackColor = AppTheme.PrimaryTint;
        _edgeSearch.FlatAppearance.MouseDownBackColor = AppTheme.SoftSurface;
        AppTheme.ApplyScrollBarTheme(_results);
        AppTheme.ApplyScrollBarTheme(_input);
        _trayMenu.BackColor = AppTheme.Surface;
        _trayMenu.ForeColor = AppTheme.Text;
        _trayMenu.Renderer = AppTheme.CreateToolStripRenderer();
        if (_emptyResult is not null)
            _emptyResult.ForeColor = AppTheme.SecondaryText;
        foreach (var card in _resultCards)
            card.ApplyTheme();
        _bubble?.ApplyTheme();
        if (IsHandleCreated) AppTheme.ApplyTitleBar(Handle);
        Invalidate(invalidateChildren: true);
    }

    private void ToggleStartup()
    {
        _settings.StartWithWindows = !_settings.StartWithWindows;
        try
        {
            _store.Save(_settings, _secrets);
            ApplyStartupRegistration();
            _startupMenuItem.Checked = _settings.StartWithWindows;
        }
        catch (Exception exception)
        {
            _settings.StartWithWindows = !_settings.StartWithWindows;
            MessageBox.Show(this, "开机启动设置失败：" + exception.Message, "简译", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ToggleSelectionButton()
    {
        _settings.ShowSelectionButton = !_settings.ShowSelectionButton;
        try
        {
            _store.Save(_settings, _secrets);
            _selectionMenuItem.Checked = _settings.ShowSelectionButton;
            ApplySelectionMonitoring();
        }
        catch (Exception exception)
        {
            _settings.ShowSelectionButton = !_settings.ShowSelectionButton;
            MessageBox.Show(this, "选词图标设置失败：" + exception.Message, "简译", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ApplyStartupRegistration()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", writable: true)
                        ?? Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", writable: true);
        if (_settings.StartWithWindows)
            key.SetValue("LinguaTray", StartupCommand());
        else
            key.DeleteValue("LinguaTray", throwOnMissingValue: false);
    }

    private static string StartupCommand()
    {
        var processPath = Environment.ProcessPath ?? Application.ExecutablePath;
        var arguments = Environment.GetCommandLineArgs();
        var processName = Path.GetFileNameWithoutExtension(processPath);
        if (processName.Equals("dotnet", StringComparison.OrdinalIgnoreCase) && arguments.Length > 0)
            return $"\"{processPath}\" \"{arguments[0]}\" --tray";
        return $"\"{processPath}\" --tray";
    }

    private void ApplyHotKey(bool showError)
    {
        var previousHotKey = _registeredHotKey;
        if (_hotKeyRegistered)
        {
            NativeMethods.UnregisterHotKey(Handle, NativeMethods.HotKeyId);
            _hotKeyRegistered = false;
        }

        if (!TryRegisterHotKeyValue(_settings.HotKey))
        {
            var validFormat = TryParseHotKey(_settings.HotKey, out _, out _);
            var restored = previousHotKey is not null && TryRegisterHotKeyValue(previousHotKey);
            _hotKeyRegistered = restored;
            _registeredHotKey = restored ? previousHotKey : null;

            if (showError)
            {
                if (restored)
                {
                    _settings.HotKey = previousHotKey!;
                    try { _store.Save(_settings, _secrets); }
                    catch (Exception exception)
                    {
                        MessageBox.Show(this, "恢复原快捷键时无法保存设置：" + exception.Message, "简译", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }

                var message = validFormat
                    ? "这个快捷键已被 Windows 或其他程序占用。已恢复之前可用的快捷键。"
                    : "快捷键格式无法识别。请点击快捷键框后直接按组合键，例如 Ctrl+Alt+T。";
                MessageBox.Show(this, message, "简译", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            else
                _trayIcon.ShowBalloonTip(3500, "简译", "默认快捷键不可用，请从托盘菜单打开设置并重新录入。", ToolTipIcon.Warning);
            return;
        }

        _hotKeyRegistered = true;
        _registeredHotKey = _settings.HotKey;
    }

    private bool TryRegisterHotKeyValue(string value)
    {
        if (!TryParseHotKey(value, out var modifiers, out var key)) return false;
        return NativeMethods.RegisterHotKey(Handle, NativeMethods.HotKeyId,
            modifiers | NativeMethods.ModNoRepeat, (uint)key);
    }

    private static bool TryParseHotKey(string value, out uint modifiers, out Keys key)
    {
        modifiers = 0;
        key = Keys.None;
        var parts = value.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2) return false;
        foreach (var part in parts)
        {
            if (part.Equals("ctrl", StringComparison.OrdinalIgnoreCase) || part.Equals("control", StringComparison.OrdinalIgnoreCase))
                modifiers |= NativeMethods.ModControl;
            else if (part.Equals("alt", StringComparison.OrdinalIgnoreCase))
                modifiers |= NativeMethods.ModAlt;
            else if (part.Equals("shift", StringComparison.OrdinalIgnoreCase))
                modifiers |= NativeMethods.ModShift;
            else if (part.Equals("win", StringComparison.OrdinalIgnoreCase) || part.Equals("windows", StringComparison.OrdinalIgnoreCase))
                modifiers |= 0x0008;
            else if (part.Length == 1 && char.IsDigit(part[0]) && key == Keys.None)
                key = (Keys)((int)Keys.D0 + part[0] - '0');
            else if (Enum.TryParse<Keys>(part, ignoreCase: true, out var parsed) && parsed != Keys.None && key == Keys.None)
                key = parsed;
            else
                return false;
        }

        return modifiers != 0 && key != Keys.None && (key & Keys.Modifiers) == 0 && key != Keys.F12;
    }

    private void ApplySelectionMonitoring()
    {
        _selectionTimer.Stop();
        _clipboardTimer.Stop();
        _selectionMonitor?.Dispose();
        _selectionMonitor = null;
        if (!_settings.ShowSelectionButton)
        {
            ClearSelectionBubble();
            return;
        }

        try
        {
            _selectionMonitor = new SelectionMonitor(
                point =>
                {
                    _pendingMousePoint = point;
                    _selectionTimer.Stop();
                    _selectionTimer.Start();
                },
                point =>
                {
                    _pendingClipboardPoint = point;
                    _clipboardTimer.Stop();
                    _clipboardTimer.Start();
                },
                ClearSelectionBubble);
        }
        catch (Win32Exception)
        {
            ClearSelectionBubble();
            _trayIcon.ShowBalloonTip(3500, "简译", "无法监听鼠标选区；快捷键和手动翻译仍可使用。", ToolTipIcon.Warning);
        }
    }

    private void TryShowSelectionBubble(Point point)
    {
        var foreground = NativeMethods.GetForegroundWindow();
        NativeMethods.GetWindowThreadProcessId(foreground, out var processId);
        if (processId == (uint)Environment.ProcessId)
        {
            if (_bubble?.Visible == true && !_bubble.Bounds.Contains(point))
                ClearSelectionBubble();
            return;
        }

        string selectedText;
        try
        {
            var focused = AutomationElement.FocusedElement;
            if (focused is null || !focused.TryGetCurrentPattern(TextPattern.Pattern, out var patternObject))
            {
                ClearSelectionBubble();
                return;
            }

            var pattern = (TextPattern)patternObject;
            var selection = pattern.GetSelection();
            selectedText = string.Join(" ", selection.Select(range => range.GetText(MaxInputLength).Trim()))
                .Trim();
        }
        catch (Exception exception) when (exception is ElementNotAvailableException or InvalidOperationException or COMException or ArgumentException)
        {
            ClearSelectionBubble();
            return;
        }

        if (selectedText.Length < 2 || selectedText.Length > MaxInputLength)
        {
            ClearSelectionBubble();
            return;
        }

        ShowSelectionBubble(selectedText, point);
    }

    private void TryShowCopiedTextBubble(Point point)
    {
        var foreground = NativeMethods.GetForegroundWindow();
        NativeMethods.GetWindowThreadProcessId(foreground, out var processId);
        if (processId == (uint)Environment.ProcessId)
        {
            ClearSelectionBubble();
            return;
        }

        string copiedText;
        try
        {
            if (!Clipboard.ContainsText())
            {
                ClearSelectionBubble();
                return;
            }

            copiedText = Clipboard.GetText(TextDataFormat.UnicodeText).Trim();
        }
        catch (Exception exception) when (exception is ExternalException or ThreadStateException or InvalidOperationException)
        {
            ClearSelectionBubble();
            return;
        }

        if (copiedText.Length < 2 || copiedText.Length > MaxInputLength)
        {
            ClearSelectionBubble();
            return;
        }

        ShowSelectionBubble(copiedText, point);
    }

    private void ShowSelectionBubble(string selectedText, Point point)
    {
        _lastSelection = selectedText;
        if (_bubble is null || _bubble.IsDisposed)
        {
            _bubble = new SelectionBubble();
            _bubble.TranslateRequested += () =>
            {
                var text = _lastSelection;
                _bubble?.Hide();
                OpenTranslator();
                _ = TranslateCurrentAsync(text);
            };
        }

        var workArea = Screen.FromPoint(point).WorkingArea;
        var location = new Point(Math.Min(point.X + 12, workArea.Right - _bubble.Width), Math.Min(point.Y + 14, workArea.Bottom - _bubble.Height));
        location.X = Math.Max(workArea.Left, location.X);
        location.Y = Math.Max(workArea.Top, location.Y);
        _bubble.Location = location;
        _bubble.Show();
    }

    private void ClearSelectionBubble()
    {
        _lastSelection = "";
        _bubble?.Hide();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == NativeMethods.WmHotKey && m.WParam.ToInt32() == NativeMethods.HotKeyId)
        {
            OpenTranslator();
            return;
        }
        if (m.Msg == NativeMethods.WmShowTranslator)
        {
            OpenTranslator();
            return;
        }
        base.WndProc(ref m);
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs eventArgs)
    {
        if (_allowExit) return;
        eventArgs.Cancel = true;
        HideTranslator();
    }

    private void ExitApplication()
    {
        _allowExit = true;
        _translationCancellation?.Cancel();
        _selectionTimer.Stop();
        _clipboardTimer.Stop();
        _selectionTimer.Dispose();
        _clipboardTimer.Dispose();
        _selectionMonitor?.Dispose();
        if (_hotKeyRegistered) NativeMethods.UnregisterHotKey(Handle, NativeMethods.HotKeyId);
        _bubble?.Dispose();
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _appIcon.Dispose();
        Close();
    }

    private sealed class ResultCard : Panel
    {
        private readonly Panel _surface = new();
        private readonly Label _title = new();
        private readonly Button _copy = new();
        private readonly TextBox _result = new();
        private readonly System.Windows.Forms.Timer _copyFeedbackTimer = new() { Interval = 1100 };
        private bool _isError;
        internal event Action<string>? CopyRequested;

        internal ResultCard(string providerName, int width)
        {
            Width = Math.Max(220, width);
            Height = 66;
            BackColor = AppTheme.Border;
            Padding = new Padding(1);
            Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;

            _surface.Dock = DockStyle.Fill;
            _surface.BackColor = AppTheme.Surface;
            _title.Text = providerName;
            _title.AutoSize = true;
            _title.Font = AppTheme.CreateFont(8.5F, FontStyle.Bold);
            _title.Location = new Point(12, 8);
            _copy.Text = "复制";
            _copy.Width = 52;
            _copy.Height = 24;
            _copy.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _copy.Location = new Point(Width - 60, 5);
            _copy.TabStop = false;
            _copy.Click += (_, _) =>
            {
                CopyRequested?.Invoke(_result.Text);
                _copy.Text = "已复制";
                _copy.Width = 56;
                _copy.Left = ClientSize.Width - _copy.Width - 10;
                _copyFeedbackTimer.Stop();
                _copyFeedbackTimer.Start();
            };
            _copyFeedbackTimer.Tick += (_, _) =>
            {
                _copyFeedbackTimer.Stop();
                _copy.Text = "复制";
                _copy.Width = 52;
                _copy.Left = ClientSize.Width - _copy.Width - 10;
            };
            _result.Text = "正在查询…";
            _result.Multiline = true;
            _result.ReadOnly = true;
            _result.BorderStyle = BorderStyle.None;
            _result.BackColor = AppTheme.Surface;
            _result.TabStop = false;
            _result.ScrollBars = ScrollBars.None;
            _result.WordWrap = true;
            _result.Location = new Point(12, 34);
            _result.Size = new Size(Width - 24, 22);
            _result.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _result.ForeColor = AppTheme.Text;
            _result.Font = AppTheme.CreateFont(9.5F);
            _result.Padding = Padding.Empty;

            _surface.Controls.Add(_title);
            _surface.Controls.Add(_copy);
            _surface.Controls.Add(_result);
            Controls.Add(_surface);
            Resize += (_, _) =>
            {
                _copy.Left = ClientSize.Width - _copy.Width - 10;
                _result.Width = ClientSize.Width - 24;
                if (_result.Text.Length > 0) UpdateResultHeight();
            };
            Disposed += (_, _) => _copyFeedbackTimer.Dispose();
            ApplyTheme();
        }

        internal void SetResult(string text, bool isError)
        {
            _result.Text = text;
            _isError = isError;
            _result.ForeColor = _isError ? AppTheme.Error : AppTheme.Text;
            UpdateResultHeight();
        }

        internal void ApplyTheme()
        {
            BackColor = AppTheme.Border;
            _surface.BackColor = AppTheme.Surface;
            _title.ForeColor = AppTheme.Primary;
            AppTheme.StyleButton(_copy);
            _copy.BackColor = AppTheme.PrimaryTint;
            _copy.ForeColor = AppTheme.Primary;
            _copy.FlatAppearance.MouseOverBackColor = AppTheme.SoftSurface;
            _result.BackColor = AppTheme.Surface;
            _result.ForeColor = _isError ? AppTheme.Error : AppTheme.Text;
            Invalidate(invalidateChildren: true);
        }

        private void UpdateResultHeight()
        {
            var measured = TextRenderer.MeasureText(_result.Text, _result.Font, new Size(Math.Max(100, _result.Width), 0),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix);
            _result.Height = Math.Max(20, measured.Height + 4);
            Height = Math.Max(66, _result.Bottom + 8);
        }
    }
}
