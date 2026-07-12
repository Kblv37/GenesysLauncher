using System.Windows.Forms;

namespace GenesysLauncher;

public sealed class CardPanel : Panel
{
    public CardPanel()
    {
        BackColor = Color.White;
        Padding = new Padding(16);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        ControlPaint.DrawBorder(e.Graphics, ClientRectangle,
            ColorTranslator.FromHtml("#E5E9F2"),
            ButtonBorderStyle.Solid);
    }
}
