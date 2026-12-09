using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using SharpShell.SharpPropertySheet;

namespace HashPeek;

public sealed class HashPropertyPage : SharpPropertyPage
{
    // Files at least this large are not hashed automatically; the user picks which hashes to compute.
    private const long AutoCalculateThresholdBytes = 700L * 1024 * 1024;

    private readonly Dictionary<string, TextBox> hashBoxes = new Dictionary<string, TextBox>();
    private readonly Dictionary<string, Button> rowButtons = new Dictionary<string, Button>();
    private readonly Label statusLabel;
    private readonly Button calculateAllButton;
    private readonly ToolTip toolTip = new ToolTip();
    private readonly Bitmap copyIcon;
    private readonly Bitmap playIcon;
    private string? currentPath;
    private bool closed;

    public HashPropertyPage()
    {
        PageTitle = "Hashes";

        var names = HashCalculator.AlgorithmNames;
        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = names.Length + 2,
            Padding = new Padding(12)
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 84));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 28));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        for (var row = 1; row <= names.Length; row++)
        {
            table.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        }
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); // absorbs leftover height

        // Header row: status text plus a button that computes everything in one pass.
        // A percent row fills the header cell; an absolute row would overflow the
        // margin-shrunk cell and clip the button's bottom border.
        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0, 2, 0, 4)
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        header.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        statusLabel = new Label { Text = "Ready", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        header.Controls.Add(statusLabel, 0, 0);

        calculateAllButton = new Button
        {
            Text = "Calculate all",
            Dock = DockStyle.Fill,
            FlatStyle = FlatStyle.Flat
        };
        calculateAllButton.Click += (_, _) =>
        {
            if (currentPath != null)
            {
                _ = CalculateAsync(currentPath, HashCalculator.AlgorithmNames);
            }
        };
        header.Controls.Add(calculateAllButton, 1, 0);

        table.Controls.Add(header, 0, 0);
        table.SetColumnSpan(header, 3);

        copyIcon = CreateCopyIcon();
        playIcon = CreatePlayIcon();
        for (var i = 0; i < names.Length; i++)
        {
            var row = i + 1;
            var name = names[i];
            table.Controls.Add(new Label { Text = name, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, row);

            var valueBox = new TextBox { ReadOnly = true, Dock = DockStyle.Fill, Text = "..." };
            table.Controls.Add(valueBox, 1, row);
            hashBoxes.Add(name, valueBox);

            // Starts as "compute this hash"; becomes the copy button once the value is ready.
            var rowButton = new Button
            {
                Image = playIcon,
                Dock = DockStyle.Fill,
                Margin = new Padding(2, 1, 2, 1),
                FlatStyle = FlatStyle.Flat,
                Tag = name
            };
            toolTip.SetToolTip(rowButton, "Calculate " + name);
            rowButton.Click += OnRowButtonClick;
            table.Controls.Add(rowButton, 2, row);
            rowButtons.Add(name, rowButton);
        }

        Controls.Add(table);
    }

    // Two overlapping outlines: a compact copy glyph that works without extra assets.
    private static Bitmap CreateCopyIcon()
    {
        var icon = new Bitmap(16, 16);
        using var graphics = Graphics.FromImage(icon);
        using var pen = new Pen(SystemColors.ControlText);
        graphics.Clear(Color.Transparent);
        graphics.DrawRectangle(pen, 1, 4, 10, 11);
        graphics.DrawRectangle(pen, 5, 1, 10, 11);
        return icon;
    }

    private static Bitmap CreatePlayIcon()
    {
        var icon = new Bitmap(16, 16);
        using var graphics = Graphics.FromImage(icon);
        using var brush = new SolidBrush(SystemColors.ControlText);
        graphics.Clear(Color.Transparent);
        graphics.FillPolygon(brush, new[] { new Point(4, 2), new Point(13, 8), new Point(4, 14) });
        return icon;
    }

    protected override void OnPropertyPageInitialised(SharpPropertySheet parent)
    {
        currentPath = parent.SelectedItemPaths.First();
        if (new FileInfo(currentPath).Length < AutoCalculateThresholdBytes)
        {
            _ = CalculateAsync(currentPath, HashCalculator.AlgorithmNames);
        }
    }

    protected override void OnPropertySheetClose()
    {
        closed = true;
        base.OnPropertySheetClose();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            copyIcon.Dispose();
            playIcon.Dispose();
            toolTip.Dispose();
        }

        base.Dispose(disposing);
    }

    private void OnRowButtonClick(object? sender, EventArgs e)
    {
        if (sender is not Button button || button.Tag is not string name)
        {
            return;
        }

        var value = hashBoxes[name].Text;
        if (value.Length > 0 && value != "...")
        {
            CopyToClipboard(value);
        }
        else if (currentPath != null)
        {
            _ = CalculateAsync(currentPath, new[] { name });
        }
    }

    private void CopyToClipboard(string text)
    {
        try
        {
            Clipboard.SetText(text);
        }
        catch (Exception ex)
        {
            // The clipboard can be locked by another process; report it instead of failing silently.
            statusLabel.Text = "Copy failed: " + ex.Message;
        }
    }

    private async Task CalculateAsync(string path, IReadOnlyCollection<string> algorithms)
    {
        OnUi(() =>
        {
            statusLabel.Text = "Calculating...";
            SetButtonsEnabled(false);
        });
        try
        {
            var progress = new Progress<int>(percent => OnUi(() =>
            {
                if (!closed)
                {
                    statusLabel.Text = $"Calculating... {percent}%";
                }
            }));
            var results = await Task.Run(() => HashCalculator.Compute(path, algorithms, progress));

            OnUi(() =>
            {
                if (closed)
                {
                    return;
                }

                foreach (var result in results)
                {
                    hashBoxes[result.Name].Text = result.Value;
                    var button = rowButtons[result.Name];
                    button.Image = copyIcon;
                    toolTip.SetToolTip(button, "Copy to clipboard");
                }

                statusLabel.Text = "Done";
                SetButtonsEnabled(true);
            });
        }
        catch (Exception ex)
        {
            OnUi(() =>
            {
                if (!closed)
                {
                    statusLabel.Text = "Failed: " + ex.Message;
                    SetButtonsEnabled(true);
                }
            });
        }
    }

    // One computation at a time: two passes over the file would only fight for the disk.
    private void SetButtonsEnabled(bool enabled)
    {
        calculateAllButton.Enabled = enabled;
        foreach (var button in rowButtons.Values)
        {
            button.Enabled = enabled;
        }
    }

    private void OnUi(Action action)
    {
        if (IsDisposed)
        {
            return;
        }

        try
        {
            if (IsHandleCreated && InvokeRequired)
            {
                BeginInvoke(action);
            }
            else
            {
                action();
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or ObjectDisposedException)
        {
            // The page was disposed between the check and the call; nothing left to update.
        }
    }
}