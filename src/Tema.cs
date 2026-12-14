using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Sniply
{
    internal sealed class AyarDugmesi : Button
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            if (Enabled) { base.OnPaint(e); return; }
            e.Graphics.Clear(Tema.Kart);
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, Color.FromArgb(164, 151, 172),
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
        }
    }

    internal sealed class DilListesi : ComboBox
    {
        public DilListesi()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnSelectedIndexChanged(System.EventArgs e)
        {
            base.OnSelectedIndexChanged(e);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Tema.Tus);
            int y = Height / 2, x = Width - y;
            TextRenderer.DrawText(g, Text, Font, new Rectangle(6, 0, Width - Height - 6, Height),
                ForeColor, TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            using (Pen kalem = new Pen(Tema.Vurgu, 1.6f)) {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.DrawLines(kalem, new Point[] {new Point(x-5,y-2),new Point(x,y+2),new Point(x+5,y-2)});
                if (Focused) g.DrawLine(kalem, 0, Height - 1, Width, Height - 1);
            }
        }
    }

    internal static class Tema
    {
        public static readonly Color Kart = Color.FromArgb(40, 34, 46);
        public static readonly Color Tus = Color.FromArgb(57, 48, 64);
        public static readonly Color Vurgu = Color.FromArgb(255, 135, 94);
        static readonly Color Yazi = Color.FromArgb(251, 246, 252);

        public static void Pencere(Form form)
        {
            form.BackColor = Color.FromArgb(26, 22, 30);
            form.ForeColor = Yazi;
            form.HandleCreated += delegate {
                int dark = 1;
                Native.DwmSetWindowAttribute(form.Handle, 20, ref dark, 4);
            };
        }

        public static Label Etiket(string text, int x, int y, float boy, bool kalin)
        {
            return new Label { Text = text, AutoSize = true, Location = new Point(x, y),
                Font = new Font("Segoe UI", boy, kalin ? FontStyle.Bold : FontStyle.Regular),
                ForeColor = kalin ? Yazi : Color.FromArgb(193, 182, 199) };
        }

        public static void Bicim(Control c, bool ana)
        {
            LinkLabel link = c as LinkLabel;
            if (link != null) {
                link.LinkColor = link.VisitedLinkColor = Vurgu;
                link.ActiveLinkColor = Yazi;
                link.LinkBehavior = LinkBehavior.HoverUnderline;
            }
            ComboBox liste = c as ComboBox;
            if (liste != null) {
                liste.FlatStyle = FlatStyle.Flat;
                liste.BackColor = Tus;
                liste.ForeColor = Yazi;
                liste.DrawMode = DrawMode.OwnerDrawFixed;
                liste.DrawItem += delegate(object sender, DrawItemEventArgs e) {
                    if (e.Index < 0 || e.Index >= liste.Items.Count) return;
                    using (Brush bg = new SolidBrush((e.State & DrawItemState.Selected) != 0 ? Color.FromArgb(81, 56, 73) : Tus))
                        e.Graphics.FillRectangle(bg, e.Bounds);
                    TextRenderer.DrawText(e.Graphics, liste.Items[e.Index].ToString(), e.Font, e.Bounds,
                        Yazi, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                };
            }
            if (c is TextBox) { c.BackColor = Tus; c.ForeColor = Yazi; }
            Button b = c as Button;
            if (b == null || b is TusDugmesi) return;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.BackColor = ana ? Color.FromArgb(255, 102, 63) : Tus;
            b.ForeColor = ana ? Color.FromArgb(51, 5, 39) : Yazi;
            b.FlatAppearance.MouseOverBackColor = ana ? Vurgu : Color.FromArgb(77, 64, 85);
            b.Cursor = Cursors.Hand;
            if (ana) b.Font = new Font("Segoe UI", 10, FontStyle.Bold);
        }

        public static void SatirlariCiz(Graphics g, float olcek)
        {
            GraphicsState state = g.Save();
            g.ScaleTransform(olcek, olcek);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (Brush kutu = new SolidBrush(Kart))
            using (Pen cizgi = new Pen(Tus))
            using (Pen simge = new Pen(Vurgu, 2f)) {
                g.DrawLine(cizgi, 26, 435, 480, 435);
                g.DrawLine(cizgi, 26, 331, 480, 331);
                for (int i = 0; i < 2; i++) {
                    int y = 124 + i * 74;
                    using (GraphicsPath p = new GraphicsPath()) {
                        p.AddArc(24, y, 24, 24, 180, 90);
                        p.AddArc(458, y, 24, 24, 270, 90);
                        p.AddArc(458, y + 40, 24, 24, 0, 90);
                        p.AddArc(24, y + 40, 24, 24, 90, 90);
                        p.CloseFigure();
                        g.FillPath(kutu, p);
                    }
                }
                simge.LineJoin = LineJoin.Round;
                g.DrawRectangle(simge, 48, 151, 14, 17);
                g.DrawLines(simge, new Point[] {new Point(43,162),new Point(42,162),new Point(42,145),new Point(56,145),new Point(56,147)});
                g.DrawLines(simge, new Point[] {new Point(42,225),new Point(63,225),new Point(57,219)});
                g.DrawLines(simge, new Point[] {new Point(63,235),new Point(42,235),new Point(48,241)});
            }
            g.Restore(state);
        }
    }
}
