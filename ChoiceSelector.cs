namespace LinguaTray;

internal sealed class ChoiceSelector : UserControl
{
    private readonly Panel _surface = new();
    private readonly Button _value = new();
    private readonly Label _arrow = new();
    private readonly ContextMenuStrip _menu = new();
    private string[] _items = [];
    private int _selectedIndex = -1;

    internal event EventHandler? SelectedIndexChanged;

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            if (value < 0 || value >= _items.Length || value == _selectedIndex) return;
            _selectedIndex = value;
            _value.Text = _items[value];
            foreach (ToolStripMenuItem item in _menu.Items)
                item.Checked = (int)item.Tag! == value;
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    internal ChoiceSelector()
    {
        Height = 30;
        MinimumSize = new Size(110, 30);
        Padding = new Padding(1);
        BackColor = AppTheme.Border;

        _surface.Dock = DockStyle.Fill;
        _surface.BackColor = AppTheme.Surface;
        _value.Dock = DockStyle.Fill;
        _value.FlatStyle = FlatStyle.Flat;
        _value.UseVisualStyleBackColor = false;
        _value.FlatAppearance.BorderSize = 0;
        _value.TextAlign = ContentAlignment.MiddleLeft;
        _value.Padding = new Padding(8, 0, 0, 0);
        _value.TabStop = true;
        _value.Click += (_, _) => ShowChoices();
        _arrow.Dock = DockStyle.Right;
        _arrow.Width = 28;
        _arrow.Text = "▾";
        _arrow.TextAlign = ContentAlignment.MiddleCenter;
        _arrow.Font = new Font("Segoe UI Symbol", 8F);
        _arrow.Cursor = Cursors.Hand;
        _arrow.Click += (_, _) => ShowChoices();
        _surface.Controls.Add(_value);
        _surface.Controls.Add(_arrow);
        Controls.Add(_surface);

        _menu.ShowImageMargin = false;
        _menu.ShowCheckMargin = true;
        _menu.Padding = new Padding(4);
        _menu.AutoSize = false;
        Resize += (_, _) => UpdateMenuSize();
        ApplyTheme();
    }

    internal void SetItems(params string[] items)
    {
        _items = items;
        _menu.Items.Clear();
        for (var index = 0; index < items.Length; index++)
        {
            var item = new ToolStripMenuItem(items[index])
            {
                Tag = index,
                CheckOnClick = false,
                AutoSize = false,
                Height = 28
            };
            item.Click += (_, _) => SelectedIndex = (int)item.Tag!;
            _menu.Items.Add(item);
        }

        if (items.Length == 0)
        {
            _selectedIndex = -1;
            _value.Text = "";
            return;
        }

        _selectedIndex = -1;
        SelectedIndex = 0;
        UpdateMenuSize();
        ApplyTheme();
    }

    internal void ApplyTheme()
    {
        BackColor = AppTheme.Border;
        _surface.BackColor = AppTheme.Surface;
        _value.BackColor = AppTheme.Surface;
        _value.ForeColor = AppTheme.Text;
        _value.Font = AppTheme.CreateFont(9F);
        _value.FlatAppearance.MouseOverBackColor = AppTheme.SoftSurface;
        _value.FlatAppearance.MouseDownBackColor = AppTheme.Border;
        _arrow.BackColor = AppTheme.Surface;
        _arrow.ForeColor = AppTheme.SecondaryText;
        _menu.BackColor = AppTheme.Surface;
        _menu.ForeColor = AppTheme.Text;
        _menu.Renderer = AppTheme.CreateToolStripRenderer();
        foreach (ToolStripMenuItem item in _menu.Items)
        {
            item.BackColor = AppTheme.Surface;
            item.ForeColor = AppTheme.Text;
            item.Font = AppTheme.CreateFont(9F);
        }
    }

    private void ShowChoices()
    {
        if (_items.Length > 0)
        {
            UpdateMenuSize();
            _menu.Show(this, new Point(0, Height));
        }
    }

    private void UpdateMenuSize()
    {
        if (_menu.Items.Count == 0) return;

        var itemWidth = Math.Max(100, Width - _menu.Padding.Horizontal - 2);
        foreach (ToolStripMenuItem item in _menu.Items)
            item.Size = new Size(itemWidth, 28);
        _menu.Size = new Size(Width, _menu.Padding.Vertical + (_menu.Items.Count * 28) + 2);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _menu.Dispose();
        base.Dispose(disposing);
    }
}
