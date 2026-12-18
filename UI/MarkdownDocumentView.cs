namespace Chatbot.UI;

// Prose remains selectable rich text; each fenced block owns its code and actions.
internal sealed class MarkdownDocumentView : Panel
{
    internal MarkdownDocumentView(string source)
    {
        BackColor = Theme.Canvas;
        DoubleBuffered = true;
        foreach (var section in MarkdownSections.Parse(source))
            Controls.Add(section.IsCode ? new CodeBlockView(section.Text, section.Language!) : new MarkdownView(section.Text));
    }

    internal int MeasureHeight(int width)
    {
        width = Math.Max(1, width);
        SuspendLayout();
        try
        {
            int y = 0;
            int gap = LogicalToDeviceUnits(10);
            foreach (Control section in Controls)
            {
                int height = section switch
                {
                    MarkdownView prose => prose.MeasureHeight(width),
                    CodeBlockView code => code.MeasureHeight(width),
                    _ => section.Height
                };
                section.Bounds = new Rectangle(0, y, width, height);
                y += height + gap;
            }
            return Math.Max(Font.Height + 5, y - gap);
        }
        finally { ResumeLayout(false); }
    }
}
