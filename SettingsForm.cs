namespace LinguaTray;

internal sealed class SettingsForm : Form
{
    private readonly Action<AppSettings, ProviderSecrets> _save;
    private readonly AppSettings _settings;
    private readonly ProviderSecrets _secrets;
    private readonly CheckBox _startup = new() { Text = "登录 Windows 后自动启动", AutoSize = true };
    private readonly CheckBox _selectionButton = new() { Text = "选中文字后显示翻译浮标", AutoSize = true };
    private readonly TextBox _hotKey = new() { Width = 170 };
    private readonly ChoiceSelector _theme = new() { Width = 110 };
    private readonly Panel _pageHost = new();
    private readonly Panel _generalPage;
    private readonly Panel _providersPage;
    private readonly Button _generalTab = new();
    private readonly Button _providersTab = new();
    private readonly Dictionary<string, CheckBox> _providerEnabled = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<TextBox>> _providerFields = new(StringComparer.OrdinalIgnoreCase);
    private bool _capturingHotKey;

    internal SettingsForm(AppSettings settings, ProviderSecrets secrets, Action<AppSettings, ProviderSecrets> save)
    {
        _save = save;
        _settings = new AppSettings
        {
            StartWithWindows = settings.StartWithWindows,
            ShowSelectionButton = settings.ShowSelectionButton,
            HotKey = settings.HotKey,
            Theme = settings.Theme,
            EnabledProviders = new Dictionary<string, bool>(settings.EnabledProviders, StringComparer.OrdinalIgnoreCase)
        };
        _secrets = new ProviderSecrets
        {
            CaiyunToken = secrets.CaiyunToken,
            BaiduAppId = secrets.BaiduAppId,
            BaiduAppSecret = secrets.BaiduAppSecret,
            YoudaoAppKey = secrets.YoudaoAppKey,
            YoudaoAppSecret = secrets.YoudaoAppSecret,
            DeepLKey = secrets.DeepLKey,
            MicrosoftKey = secrets.MicrosoftKey,
            MicrosoftRegion = secrets.MicrosoftRegion,
            GoogleKey = secrets.GoogleKey
        };

        Text = "简译设置";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        KeyPreview = true;
        ClientSize = new Size(388, 420);
        Font = AppTheme.CreateFont(9F);
        BackColor = AppTheme.Canvas;
        ForeColor = AppTheme.Text;
        KeyDown += (_, eventArgs) =>
        {
            if (eventArgs.KeyCode != Keys.Escape) return;
            if (_capturingHotKey)
                CancelHotKeyCapture();
            else
                Close();
            eventArgs.Handled = true;
            eventArgs.SuppressKeyPress = true;
        };

        _generalPage = BuildGeneralPage();
        _providersPage = BuildProvidersPage();
        _generalPage.Dock = DockStyle.Fill;
        _providersPage.Dock = DockStyle.Fill;
        _providersPage.Visible = false;
        _pageHost.Dock = DockStyle.Fill;
        _pageHost.BackColor = AppTheme.Canvas;
        _pageHost.Controls.Add(_generalPage);
        _pageHost.Controls.Add(_providersPage);

        var tabs = new Panel
        {
            Dock = DockStyle.Top,
            Height = 42,
            Padding = new Padding(18, 5, 18, 5),
            BackColor = AppTheme.Canvas
        };
        _generalTab.Text = "常规";
        _generalTab.Size = new Size(88, 32);
        _generalTab.Location = new Point(18, 5);
        _generalTab.Click += (_, _) => ShowSettingsPage(providers: false);
        _providersTab.Text = "翻译来源";
        _providersTab.Size = new Size(96, 32);
        _providersTab.Location = new Point(110, 5);
        _providersTab.Click += (_, _) => ShowSettingsPage(providers: true);
        tabs.Controls.Add(_generalTab);
        tabs.Controls.Add(_providersTab);
        StyleTabButton(_generalTab, selected: true);
        StyleTabButton(_providersTab, selected: false);

        var footer = new Panel { Dock = DockStyle.Bottom, Height = 54, BackColor = AppTheme.Canvas, Padding = new Padding(10) };
        footer.Paint += (_, args) =>
        {
            using var pen = new Pen(AppTheme.Border);
            args.Graphics.DrawLine(pen, 0, 0, footer.ClientSize.Width, 0);
        };
        var saveButton = new Button { Text = "保存设置", Width = 92, Height = 32, Anchor = AnchorStyles.Right | AnchorStyles.Top };
        AppTheme.StyleButton(saveButton, primary: true);
        saveButton.Location = new Point(footer.ClientSize.Width - saveButton.Width - 12, 10);
        saveButton.Click += SaveAndClose;
        footer.Resize += (_, _) => saveButton.Left = footer.ClientSize.Width - saveButton.Width - 12;
        footer.Controls.Add(saveButton);

        Controls.Add(footer);
        Controls.Add(_pageHost);
        Controls.Add(tabs);
        AcceptButton = saveButton;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        AppTheme.ApplyTitleBar(Handle);
    }

    private Panel BuildGeneralPage()
    {
        var page = new Panel { Padding = new Padding(18), BackColor = AppTheme.Canvas, ForeColor = AppTheme.Text };
        _startup.Checked = _settings.StartWithWindows;
        _selectionButton.Checked = _settings.ShowSelectionButton;
        _startup.BackColor = AppTheme.Canvas;
        _selectionButton.BackColor = AppTheme.Canvas;
        _startup.ForeColor = AppTheme.Text;
        _selectionButton.ForeColor = AppTheme.Text;
        _startup.Font = AppTheme.CreateFont(9F);
        _selectionButton.Font = AppTheme.CreateFont(9F);
        _hotKey.Text = _settings.HotKey;
        _hotKey.ReadOnly = true;
        _hotKey.Cursor = Cursors.Hand;
        AppTheme.StyleTextBox(_hotKey);
        _hotKey.GotFocus += (_, _) => BeginHotKeyCapture();
        _hotKey.LostFocus += (_, _) => CancelHotKeyCapture();
        _hotKey.KeyDown += CaptureHotKey;
        _theme.SetItems("浅色", "深色");
        _theme.SelectedIndex = _settings.Theme == AppThemeMode.Dark ? 1 : 0;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 2,
            RowCount = 6,
            AutoSize = true,
            BackColor = AppTheme.Canvas,
            Padding = Padding.Empty,
            Margin = Padding.Empty
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 126));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        _startup.Margin = new Padding(0, 2, 0, 10);
        _selectionButton.Margin = new Padding(0, 0, 0, 10);
        layout.Controls.Add(_startup, 0, 0);
        layout.SetColumnSpan(_startup, 2);
        layout.Controls.Add(_selectionButton, 0, 1);
        layout.SetColumnSpan(_selectionButton, 2);
        layout.Controls.Add(new Label { Text = "打开窗口快捷键", AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = AppTheme.Text, Margin = new Padding(0, 4, 0, 0) }, 0, 2);
        layout.Controls.Add(_hotKey, 1, 2);
        layout.Controls.Add(new Label { Text = "主题风格", AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = AppTheme.Text, Margin = new Padding(0, 4, 0, 0) }, 0, 3);
        layout.Controls.Add(_theme, 1, 3);
        layout.Controls.Add(new Label
        {
            Text = "点击输入框后按组合键（至少含 Ctrl、Alt 或 Shift）。此快捷键打开翻译窗口；选中文字可按 Ctrl+C 显示浮标。",
            AutoSize = true,
            MaximumSize = new Size(350, 0),
            ForeColor = AppTheme.SecondaryText,
            Font = AppTheme.CreateFont(8.5F),
            Margin = new Padding(0, 7, 0, 8)
        }, 1, 4);

        var note = new Panel { BackColor = AppTheme.PrimaryTint, Margin = new Padding(0, 4, 0, 0), Padding = new Padding(10), Height = 68, Dock = DockStyle.Fill };
        var noteText = new Label
        {
            Text = "选区由 Windows 辅助功能读取；按 Ctrl+C 时短暂读取剪贴板补充识别，不保存内容。翻译只发送给启用来源，密钥加密保存在本机。",
            Dock = DockStyle.Fill,
            ForeColor = AppTheme.SecondaryText,
            Font = AppTheme.CreateFont(8.5F),
            AutoEllipsis = true
        };
        note.Controls.Add(noteText);
        layout.Controls.Add(note, 1, 5);
        layout.SetColumnSpan(note, 2);
        page.Controls.Add(layout);
        return page;
    }

    private Panel BuildProvidersPage()
    {
        var page = new Panel { BackColor = AppTheme.Canvas, ForeColor = AppTheme.Text };
        var hint = new Label
        {
            Text = "启用的来源会同时请求。建议只启用已配置的来源，避免产生不必要的用量。",
            Dock = DockStyle.Top,
            Height = 42,
            ForeColor = AppTheme.SecondaryText,
            BackColor = AppTheme.Canvas,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(12, 0, 8, 0),
            Font = AppTheme.CreateFont(8.5F)
        };
        var scroll = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Padding = new Padding(12, 4, 12, 12),
            BackColor = AppTheme.Canvas
        };
        AppTheme.ApplyScrollBarTheme(scroll);
        scroll.SizeChanged += (_, _) =>
        {
            foreach (Control control in scroll.Controls)
                control.Width = Math.Max(280, scroll.ClientSize.Width - 28);
        };

        AddProviderCard(scroll, "caiyun", "彩云小译", ["API 令牌"], [_secrets.CaiyunToken]);
        AddProviderCard(scroll, "baidu", "百度翻译", ["APP ID", "密钥"], [_secrets.BaiduAppId, _secrets.BaiduAppSecret]);
        AddProviderCard(scroll, "youdao", "有道翻译", ["应用 ID", "应用密钥"], [_secrets.YoudaoAppKey, _secrets.YoudaoAppSecret]);
        AddProviderCard(scroll, "deepl", "DeepL", ["API 密钥"], [_secrets.DeepLKey]);
        AddProviderCard(scroll, "microsoft", "Microsoft Translator", ["API 密钥", "区域（可留空）"], [_secrets.MicrosoftKey, _secrets.MicrosoftRegion]);
        AddProviderCard(scroll, "google", "Google 翻译", ["Cloud Translation v2 API 密钥"], [_secrets.GoogleKey]);

        page.Controls.Add(scroll);
        page.Controls.Add(hint);
        return page;
    }

    private void AddProviderCard(FlowLayoutPanel parent, string id, string title, string[] fieldLabels, string[] values)
    {
        var card = new Panel
        {
            Width = Math.Max(280, parent.ClientSize.Width - 28),
            Height = 42 + fieldLabels.Length * 32,
            BackColor = AppTheme.Border,
            Padding = new Padding(1),
            Margin = new Padding(0, 0, 0, 9)
        };
        var surface = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.Surface };
        var titleLabel = new Label
        {
            Text = title,
            AutoSize = true,
            Font = AppTheme.CreateFont(9F, FontStyle.Bold),
            ForeColor = AppTheme.Text,
            Location = new Point(12, 8)
        };
        var enabled = new CheckBox
        {
            Text = "启用",
            AutoSize = true,
            Checked = _settings.IsProviderEnabled(id),
            ForeColor = AppTheme.SecondaryText,
            BackColor = AppTheme.Surface,
            Font = AppTheme.CreateFont(8.5F),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Top = 7
        };
        _providerEnabled[id] = enabled;
        surface.Controls.Add(titleLabel);
        surface.Controls.Add(enabled);

        var fields = new List<TextBox>();
        for (var index = 0; index < fieldLabels.Length; index++)
        {
            var rowTop = 34 + index * 32;
            var label = new Label
            {
                Text = fieldLabels[index],
                AutoSize = true,
                ForeColor = AppTheme.SecondaryText,
                Font = AppTheme.CreateFont(8.5F),
                Location = new Point(12, rowTop + 5)
            };
            var box = new TextBox
            {
                Location = new Point(128, rowTop),
                Width = Math.Max(120, card.Width - 144),
                Height = 24,
                Text = values[index],
                UseSystemPasswordChar = !fieldLabels[index].Contains("区域", StringComparison.Ordinal),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            AppTheme.StyleTextBox(box);
            fields.Add(box);
            surface.Controls.Add(label);
            surface.Controls.Add(box);
        }

        _providerFields[id] = fields;
        surface.Resize += (_, _) =>
        {
            enabled.Left = surface.ClientSize.Width - enabled.Width - 12;
            foreach (var box in fields)
                box.Width = Math.Max(120, surface.ClientSize.Width - box.Left - 12);
        };
        card.Controls.Add(surface);
        parent.Controls.Add(card);
    }

    private void ShowSettingsPage(bool providers)
    {
        _generalPage.Visible = !providers;
        _providersPage.Visible = providers;
        StyleTabButton(_generalTab, selected: !providers);
        StyleTabButton(_providersTab, selected: providers);
    }

    private static void StyleTabButton(Button button, bool selected)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.UseVisualStyleBackColor = false;
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = selected ? AppTheme.Surface : AppTheme.SoftSurface;
        button.FlatAppearance.MouseDownBackColor = AppTheme.PrimaryTint;
        button.BackColor = selected ? AppTheme.Surface : AppTheme.Canvas;
        button.ForeColor = selected ? AppTheme.Primary : AppTheme.SecondaryText;
        button.Font = AppTheme.CreateFont(9F, selected ? FontStyle.Bold : FontStyle.Regular);
        button.Cursor = Cursors.Hand;
    }

    private void BeginHotKeyCapture()
    {
        _capturingHotKey = true;
        _hotKey.Text = "按下快捷键组合…";
        _hotKey.SelectAll();
    }

    private void CancelHotKeyCapture()
    {
        if (!_capturingHotKey) return;
        _capturingHotKey = false;
        _hotKey.Text = _settings.HotKey;
    }

    private void CaptureHotKey(object? sender, KeyEventArgs eventArgs)
    {
        if (!_capturingHotKey) return;
        eventArgs.Handled = true;
        eventArgs.SuppressKeyPress = true;
        if (eventArgs.KeyCode == Keys.Escape)
        {
            CancelHotKeyCapture();
            return;
        }

        var key = eventArgs.KeyCode;
        var control = eventArgs.Control || key is Keys.ControlKey or Keys.LControlKey or Keys.RControlKey;
        var alt = eventArgs.Alt || key is Keys.Menu or Keys.LMenu or Keys.RMenu;
        var shift = eventArgs.Shift || key is Keys.ShiftKey or Keys.LShiftKey or Keys.RShiftKey;
        var modifiers = new List<string>();
        if (control) modifiers.Add("Ctrl");
        if (alt) modifiers.Add("Alt");
        if (shift) modifiers.Add("Shift");

        if (key is Keys.ControlKey or Keys.LControlKey or Keys.RControlKey or Keys.Menu or Keys.LMenu or Keys.RMenu
            or Keys.ShiftKey or Keys.LShiftKey or Keys.RShiftKey)
        {
            _hotKey.Text = modifiers.Count == 0 ? "按下快捷键组合…" : string.Join("+", modifiers) + "+…";
            return;
        }

        if (modifiers.Count == 0)
        {
            _hotKey.Text = "请同时按 Ctrl、Alt 或 Shift";
            return;
        }

        var keyValue = (int)key;
        var keyName = keyValue >= (int)Keys.D0 && keyValue <= (int)Keys.D9
            ? (keyValue - (int)Keys.D0).ToString()
            : key == Keys.Return ? "Enter" : key.ToString();
        modifiers.Add(keyName);
        _hotKey.Text = string.Join("+", modifiers);
        _capturingHotKey = false;
    }

    private void SaveAndClose(object? sender, EventArgs e)
    {
        _settings.StartWithWindows = _startup.Checked;
        _settings.ShowSelectionButton = _selectionButton.Checked;
        _settings.HotKey = _hotKey.Text.Trim();
        _settings.Theme = _theme.SelectedIndex == 1 ? AppThemeMode.Dark : AppThemeMode.Light;
        foreach (var pair in _providerEnabled)
            _settings.EnabledProviders[pair.Key] = pair.Value.Checked;

        _secrets.CaiyunToken = Value("caiyun", 0);
        _secrets.BaiduAppId = Value("baidu", 0);
        _secrets.BaiduAppSecret = Value("baidu", 1);
        _secrets.YoudaoAppKey = Value("youdao", 0);
        _secrets.YoudaoAppSecret = Value("youdao", 1);
        _secrets.DeepLKey = Value("deepl", 0);
        _secrets.MicrosoftKey = Value("microsoft", 0);
        _secrets.MicrosoftRegion = Value("microsoft", 1);
        _secrets.GoogleKey = Value("google", 0);

        try
        {
            _save(_settings, _secrets);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception exception)
        {
            MessageBox.Show(this, "设置保存失败：" + exception.Message, "简译", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private string Value(string providerId, int index) => _providerFields[providerId][index].Text.Trim();
}
