namespace Chatbot.UI;

internal class SettingsSection : FlowLayoutPanel
{
    internal SettingsSection()
    {
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        FlowDirection = FlowDirection.TopDown;
        WrapContents = false;
        Margin = Padding.Empty;
        BackColor = Theme.Canvas;
    }

    internal Label AddText(string text, Font font, Color color, int bottom = 10)
    {
        var label = new Label
        {
            Text = text, Font = font, ForeColor = color, UseMnemonic = false,
            AutoSize = true, Margin = new Padding(0, 0, 0, bottom)
        };
        Controls.Add(label);
        return label;
    }

    internal void AddField(string title, Control input)
    {
        AddText(title, Font, Theme.Ink, 5);
        var frame = new RoundedSurface
        {
            Surface = Color.White, BackColor = Theme.Canvas, Outline = Theme.Border,
            CornerRadius = 8, Height = 40, Margin = new Padding(0, 0, 0, 14)
        };
        frame.Controls.Add(input);
        GlyphView? arrow = null;
        if (input is ComboBox picker)
        {
            var chevron = new GlyphView
            {
                Glyph = Glyph.Chevron, Surface = Color.White, BackColor = Color.White,
                ForeColor = Theme.Muted, IconPadding = 3, CornerRadius = 0, Cursor = Cursors.Hand
            };
            arrow = chevron;
            frame.Controls.Add(chevron);
            chevron.BringToFront();
            chevron.Click += (_, _) =>
            {
                if (!picker.Enabled) return;
                picker.Focus();
                picker.DroppedDown = !picker.DroppedDown;
            };
            picker.EnabledChanged += (_, _) =>
                chevron.Cursor = picker.Enabled ? Cursors.Hand : Cursors.Default;
        }
        frame.SizeChanged += (_, _) => FitInput();
        input.FontChanged += (_, _) => FitInput();
        FitInput();
        Controls.Add(frame);

        void FitInput()
        {
            int inset = LogicalToDeviceUnits(10);
            int height = input.PreferredSize.Height;
            input.Bounds = new Rectangle(inset, Math.Max(0, (frame.ClientSize.Height - height) / 2),
                Math.Max(1, frame.ClientSize.Width - inset * 2), height);
            if (arrow is not null)
            {
                int width = Math.Min(input.Width, LogicalToDeviceUnits(23));
                arrow.Bounds = new Rectangle(input.Right - width, input.Top, width, input.Height);
            }
        }
    }

    internal void FitWidth(int width)
    {
        SuspendLayout();
        foreach (Control child in Controls)
        {
            int available = Math.Max(1, width - child.Margin.Horizontal);
            if (child is SettingsSection section)
                section.FitWidth(available);
            else if (child is Label label)
                label.MaximumSize = new Size(available, 0);
            else if (child is ChatButton button)
            {
                int textWidth = TextRenderer.MeasureText(button.Text, button.Font, Size.Empty,
                    TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
                button.Width = Math.Min(available, textWidth + LogicalToDeviceUnits(36));
            }
            else
                child.Width = available;
        }
        ResumeLayout(true);
    }

    internal static TextBox TextField(string accessibleName, int maxLength) => new()
    {
        AccessibleName = accessibleName, MaxLength = maxLength, BorderStyle = BorderStyle.None,
        BackColor = Color.White, ForeColor = Theme.Ink
    };

    internal static ComboBox Picker(string accessibleName) => new()
    {
        AccessibleName = accessibleName, DropDownStyle = ComboBoxStyle.DropDownList,
        FlatStyle = FlatStyle.Flat, BackColor = Color.White, ForeColor = Theme.Ink
    };
}
