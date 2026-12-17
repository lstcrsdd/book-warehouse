using Npgsql;

namespace BookWarehouse;

internal static class Design
{
    internal static readonly Color Ink = Color.FromArgb(25, 46, 60);
    internal static readonly Color Paper = Color.FromArgb(241, 246, 248);
    internal static readonly Color Accent = Color.FromArgb(0, 100, 92);
    internal static readonly Color Soft = Color.FromArgb(218, 237, 236);
    internal static readonly Color Muted = Color.FromArgb(65, 87, 105);
    internal static readonly Color Alert = Color.FromArgb(151, 59, 23);
    internal static Font Face(float size = 10f, bool bold = false) =>
        new("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular);

    // Положительные размеры заданы в логических пикселях, отрицательные — в долях.
    internal static TableLayoutPanel Layout(int[] columns, int[] rows)
    {
        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            RowCount = rows.Length,
            ColumnCount = columns.Length
        };
        foreach (int width in columns)
            table.ColumnStyles.Add(new ColumnStyle(width > 0 ? SizeType.Absolute : SizeType.Percent, Math.Abs(width)));
        foreach (int height in rows)
            table.RowStyles.Add(new RowStyle(height > 0 ? SizeType.Absolute : SizeType.Percent, Math.Abs(height)));
        return table;
    }

    internal static TableLayoutPanel Line(int[] widths, params Control[] children)
    {
        var row = Layout(widths, [-100]);
        for (int i = 0; i < children.Length; i++) row.Controls.Add(children[i], i, 0);
        return row;
    }

    internal static Label Label(string value, float size = 10, bool bold = false, Color? color = null) =>
        new()
        {
            Text = value,
            Font = Face(size, bold),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            ForeColor = color ?? Ink,
            UseMnemonic = false,
            Margin = new Padding(4, 0, 4, 0)
        };

    internal static Button Button(string value, bool primary = false)
    {
        var control = new Button
        {
            Dock = DockStyle.Fill,
            Text = value,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Font = Face(10, true),
            ForeColor = primary ? Color.White : Ink,
            BackColor = primary ? Accent : Color.White,
            Margin = new Padding(4)
        };
        control.FlatAppearance.BorderSize = primary ? 0 : 1;
        control.FlatAppearance.BorderColor = Color.FromArgb(201, 218, 223);
        control.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(0, 81, 76) : Soft;
        if (primary)
            control.EnabledChanged += (_, _) => control.BackColor = control.Enabled ? Accent : Color.FromArgb(224, 232, 235);
        return control;
    }

    internal static ComboBox Select() => new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList,
        Anchor = AnchorStyles.Left | AnchorStyles.Right,
        Margin = new Padding(4),
        IntegralHeight = false,
        DropDownHeight = 250,
        Font = Face(11)
    };

    internal static TextBox Input(int length = 200) => new()
    {
        Anchor = AnchorStyles.Left | AnchorStyles.Right,
        Margin = new Padding(4),
        Font = Face(11),
        MaxLength = length
    };

    internal static NumericUpDown Number(decimal min, decimal max, decimal value, int decimals = 0) => new()
    {
        Anchor = AnchorStyles.Left | AnchorStyles.Right,
        Margin = new Padding(4),
        Font = Face(11),
        Minimum = min,
        Maximum = max,
        Value = value,
        DecimalPlaces = decimals,
        ThousandsSeparator = true
    };

    internal static void Fill(ComboBox box, Choice[] values, int? id = null)
    {
        box.Items.Clear();
        box.Items.AddRange(values);
        if (values.Length > 0) box.SelectedIndex = Math.Max(0, Array.FindIndex(values, v => v.Id == id));
    }

    internal static int SelectedId(ComboBox box) => (box.SelectedItem as Choice)?.Id ?? 0;

    internal static DataGridView Grid(params (string property, string title, int width, string format)[] columns)
    {
        var grid = new DataGridView
        {
            ReadOnly = true,
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            Margin = new Padding(4),
            AutoGenerateColumns = false,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false,
            AllowUserToResizeRows = false,
            MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            BackgroundColor = Color.White,
            EnableHeadersVisualStyles = false,
            GridColor = Color.FromArgb(223, 232, 236),
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
            ColumnHeadersHeight = 38,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        };
        grid.RowTemplate.Height = 34;
        grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Ink,
            ForeColor = Color.White,
            SelectionBackColor = Ink,
            SelectionForeColor = Color.White,
            Font = Face(9.5f, true),
            Padding = new Padding(4, 0, 4, 0)
        };
        grid.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Color.White,
            ForeColor = Ink,
            Font = Face(10),
            Padding = new Padding(4, 0, 4, 0),
            SelectionBackColor = Color.FromArgb(193, 231, 228),
            SelectionForeColor = Ink
        };
        foreach (var (property, title, width, format) in columns)
        {
            var col = new DataGridViewTextBoxColumn
            {
                Name = property,
                DataPropertyName = property,
                HeaderText = title,
                FillWeight = width,
                MinimumWidth = (int)(width * 0.75),
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            col.DefaultCellStyle.Format = format;
            if (format.StartsWith("N"))
                col.DefaultCellStyle.Alignment = col.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
            grid.Columns.Add(col);
        }
        return grid;
    }

    internal static void ShowError(Form owner, Exception ex)
    {
        string message = ex switch
        {
            PostgresException pg => pg.MessageText,
            NpgsqlException or TimeoutException => "Не удалось выполнить запрос. Проверьте подключение к PostgreSQL.",
            _ => ex.Message
        };
        MessageBox.Show(owner, message, "Складской учёт книг", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}

internal abstract class WarehouseForm : Form
{
    protected readonly TableLayoutPanel Body;
    private bool busy;

    protected WarehouseForm(string caption, int width, int height, int[] rows, bool dialog = false)
    {
        Text = caption;
        Font = Design.Face();
        BackColor = Design.Paper;
        ForeColor = Design.Ink;
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(width, height);
        MinimumSize = new Size(Math.Min(width, 950), Math.Min(height, 520));
        Padding = new Padding(18, 12, 18, 12);
        if (dialog)
        {
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
        }
        Body = Design.Layout([-100], rows);
        Controls.Add(Body);
        Load += async (_, _) => await RunAsync(LoadDataAsync);
        FormClosing += (_, e) => { if (busy && DialogResult == DialogResult.None) e.Cancel = true; };
    }

    protected virtual Task LoadDataAsync() => Task.CompletedTask;
    protected void Row(int index, Control control) => Body.Controls.Add(control, 0, index);

    protected async Task RunAsync(Func<Task> action)
    {
        if (busy) return;
        busy = true;
        UseWaitCursor = true;
        try { await action(); }
        catch (Exception ex)
        {
            Design.ShowError(this, ex);
        }
        finally
        {
            UseWaitCursor = false;
            busy = false;
        }
    }

    protected Button ActionButton(string text, Func<Task> action, bool primary = false)
    {
        var button = Design.Button(text, primary);
        button.Click += async (_, _) => await RunAsync(action);
        return button;
    }

    protected Button Dismiss(string text = "Закрыть")
    {
        var button = Design.Button(text);
        button.DialogResult = DialogResult.Cancel;
        CancelButton = button;
        return button;
    }
}
