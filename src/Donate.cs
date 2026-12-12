using System;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace AimpYandexMusic
{
    /// <summary>
    /// Поддержать автора: Boosty и USDT. Те же реквизиты, что в Qwidamp
    /// (anridro/qwidamp: app.js и browser/common/options.js) — меняете там, поменяйте и здесь.
    /// </summary>
    internal static class Donate
    {
        public const string Boosty = "https://boosty.to/anridro";
        public const string QwidampUrl = "https://github.com/anridro/qwidamp";
        public const string Why = "Плагин бесплатный, без рекламы и с открытым кодом. Ваша поддержка помогает развивать его и Qwidamp — " +
                                  "это время на новые функции и исправления.";

        internal sealed class Wallet
        {
            public string Net, Note, Address, Qr;
            public int Size;
        }

        public static readonly Wallet[] Wallets =
        {
            new Wallet { Net = "TRON (TRC20)", Note = "комиссия ниже", Address = "TWLUGt7f2NdEBPqYKy3gFzkmZN5Cr1ubnq", Size = 29,
                Qr = "M0 0h7v1h-7zM8 0h1v1h-1zM11 0h1v1h-1zM17 0h2v1h-2zM22 0h7v1h-7zM0 1h1v1h-1zM6 1h1v1h-1zM9 1h2v1h-2zM16 1h5v1h-5zM22 1h1v1h-1zM28 1h1v1h-1zM0 2h1v1h-1zM2 2h3v1h-3zM6 2h1v1h-1zM10 2h1v1h-1zM12 2h2v1h-2zM15 2h5v1h-5zM22 2h1v1h-1zM24 2h3v1h-3zM28 2h1v1h-1zM0 3h1v1h-1zM2 3h3v1h-3zM6 3h1v1h-1zM8 3h2v1h-2zM14 3h3v1h-3zM18 3h3v1h-3zM22 3h1v1h-1zM24 3h3v1h-3zM28 3h1v1h-1zM0 4h1v1h-1zM2 4h3v1h-3zM6 4h1v1h-1zM8 4h3v1h-3zM12 4h3v1h-3zM16 4h3v1h-3zM22 4h1v1h-1zM24 4h3v1h-3zM28 4h1v1h-1zM0 5h1v1h-1zM6 5h1v1h-1zM8 5h1v1h-1zM11 5h5v1h-5zM19 5h2v1h-2zM22 5h1v1h-1zM28 5h1v1h-1zM0 6h7v1h-7zM8 6h1v1h-1zM10 6h1v1h-1zM12 6h1v1h-1zM14 6h1v1h-1zM16 6h1v1h-1zM18 6h1v1h-1zM20 6h1v1h-1zM22 6h7v1h-7zM8 7h1v1h-1zM10 7h1v1h-1zM12 7h1v1h-1zM14 7h1v1h-1zM17 7h4v1h-4zM0 8h1v1h-1zM4 8h1v1h-1zM6 8h4v1h-4zM11 8h1v1h-1zM13 8h3v1h-3zM19 8h7v1h-7zM28 8h1v1h-1zM0 9h1v1h-1zM4 9h2v1h-2zM7 9h4v1h-4zM12 9h1v1h-1zM17 9h1v1h-1zM19 9h1v1h-1zM23 9h2v1h-2zM26 9h2v1h-2zM0 10h1v1h-1zM3 10h1v1h-1zM6 10h1v1h-1zM9 10h2v1h-2zM13 10h3v1h-3zM20 10h3v1h-3zM25 10h1v1h-1zM28 10h1v1h-1zM4 11h2v1h-2zM8 11h1v1h-1zM13 11h1v1h-1zM15 11h3v1h-3zM19 11h3v1h-3zM25 11h1v1h-1zM27 11h2v1h-2zM1 12h6v1h-6zM9 12h1v1h-1zM11 12h3v1h-3zM16 12h1v1h-1zM19 12h3v1h-3zM24 12h5v1h-5zM0 13h1v1h-1zM7 13h1v1h-1zM9 13h2v1h-2zM13 13h6v1h-6zM21 13h1v1h-1zM23 13h2v1h-2zM26 13h1v1h-1zM1 14h2v1h-2zM5 14h2v1h-2zM8 14h1v1h-1zM12 14h1v1h-1zM15 14h2v1h-2zM18 14h1v1h-1zM20 14h4v1h-4zM25 14h2v1h-2zM28 14h1v1h-1zM1 15h2v1h-2zM5 15h1v1h-1zM7 15h1v1h-1zM9 15h3v1h-3zM14 15h1v1h-1zM17 15h1v1h-1zM19 15h1v1h-1zM21 15h2v1h-2zM25 15h1v1h-1zM1 16h4v1h-4zM6 16h3v1h-3zM11 16h5v1h-5zM17 16h3v1h-3zM21 16h1v1h-1zM27 16h1v1h-1zM0 17h5v1h-5zM9 17h1v1h-1zM12 17h1v1h-1zM15 17h2v1h-2zM20 17h5v1h-5zM26 17h2v1h-2zM2 18h1v1h-1zM4 18h4v1h-4zM9 18h3v1h-3zM13 18h6v1h-6zM20 18h5v1h-5zM28 18h1v1h-1zM2 19h2v1h-2zM8 19h2v1h-2zM11 19h1v1h-1zM13 19h1v1h-1zM16 19h3v1h-3zM22 19h1v1h-1zM24 19h1v1h-1zM27 19h2v1h-2zM0 20h2v1h-2zM5 20h2v1h-2zM8 20h1v1h-1zM10 20h2v1h-2zM13 20h1v1h-1zM20 20h5v1h-5zM27 20h1v1h-1zM8 21h1v1h-1zM11 21h6v1h-6zM18 21h1v1h-1zM20 21h1v1h-1zM24 21h1v1h-1zM26 21h2v1h-2zM0 22h7v1h-7zM8 22h1v1h-1zM12 22h1v1h-1zM15 22h1v1h-1zM19 22h2v1h-2zM22 22h1v1h-1zM24 22h3v1h-3zM28 22h1v1h-1zM0 23h1v1h-1zM6 23h1v1h-1zM11 23h2v1h-2zM14 23h2v1h-2zM17 23h4v1h-4zM24 23h2v1h-2zM27 23h1v1h-1zM0 24h1v1h-1zM2 24h3v1h-3zM6 24h1v1h-1zM8 24h1v1h-1zM10 24h1v1h-1zM13 24h2v1h-2zM16 24h2v1h-2zM19 24h7v1h-7zM0 25h1v1h-1zM2 25h3v1h-3zM6 25h1v1h-1zM9 25h1v1h-1zM11 25h1v1h-1zM15 25h2v1h-2zM21 25h1v1h-1zM24 25h1v1h-1zM26 25h1v1h-1zM28 25h1v1h-1zM0 26h1v1h-1zM2 26h3v1h-3zM6 26h1v1h-1zM9 26h1v1h-1zM11 26h1v1h-1zM14 26h2v1h-2zM20 26h1v1h-1zM22 26h1v1h-1zM26 26h3v1h-3zM0 27h1v1h-1zM6 27h1v1h-1zM10 27h3v1h-3zM14 27h4v1h-4zM21 27h1v1h-1zM23 27h2v1h-2zM27 27h2v1h-2zM0 28h7v1h-7zM8 28h1v1h-1zM11 28h4v1h-4zM16 28h3v1h-3zM20 28h2v1h-2zM24 28h1v1h-1zM27 28h1v1h-1z" },
            new Wallet { Net = "Ethereum (ERC20)", Note = "", Address = "0xa881797747289d781ef745b22053cbe34f732e60", Size = 29,
                Qr = "M0 0h7v1h-7zM11 0h2v1h-2zM14 0h1v1h-1zM19 0h1v1h-1zM22 0h7v1h-7zM0 1h1v1h-1zM6 1h1v1h-1zM9 1h1v1h-1zM11 1h1v1h-1zM13 1h3v1h-3zM20 1h1v1h-1zM22 1h1v1h-1zM28 1h1v1h-1zM0 2h1v1h-1zM2 2h3v1h-3zM6 2h1v1h-1zM8 2h5v1h-5zM14 2h1v1h-1zM16 2h1v1h-1zM18 2h3v1h-3zM22 2h1v1h-1zM24 2h3v1h-3zM28 2h1v1h-1zM0 3h1v1h-1zM2 3h3v1h-3zM6 3h1v1h-1zM8 3h4v1h-4zM13 3h1v1h-1zM15 3h1v1h-1zM17 3h2v1h-2zM20 3h1v1h-1zM22 3h1v1h-1zM24 3h3v1h-3zM28 3h1v1h-1zM0 4h1v1h-1zM2 4h3v1h-3zM6 4h1v1h-1zM8 4h2v1h-2zM11 4h2v1h-2zM14 4h1v1h-1zM16 4h1v1h-1zM19 4h1v1h-1zM22 4h1v1h-1zM24 4h3v1h-3zM28 4h1v1h-1zM0 5h1v1h-1zM6 5h1v1h-1zM8 5h1v1h-1zM11 5h1v1h-1zM13 5h1v1h-1zM15 5h1v1h-1zM22 5h1v1h-1zM28 5h1v1h-1zM0 6h7v1h-7zM8 6h1v1h-1zM10 6h1v1h-1zM12 6h1v1h-1zM14 6h1v1h-1zM16 6h1v1h-1zM18 6h1v1h-1zM20 6h1v1h-1zM22 6h7v1h-7zM8 7h4v1h-4zM14 7h3v1h-3zM19 7h2v1h-2zM0 8h1v1h-1zM2 8h5v1h-5zM9 8h2v1h-2zM12 8h2v1h-2zM15 8h3v1h-3zM22 8h5v1h-5zM4 9h1v1h-1zM7 9h1v1h-1zM10 9h1v1h-1zM14 9h1v1h-1zM18 9h3v1h-3zM22 9h1v1h-1zM24 9h1v1h-1zM26 9h1v1h-1zM28 9h1v1h-1zM0 10h1v1h-1zM5 10h3v1h-3zM13 10h1v1h-1zM15 10h4v1h-4zM20 10h2v1h-2zM23 10h1v1h-1zM27 10h1v1h-1zM3 11h3v1h-3zM8 11h2v1h-2zM11 11h1v1h-1zM18 11h1v1h-1zM20 11h5v1h-5zM0 12h2v1h-2zM4 12h3v1h-3zM8 12h3v1h-3zM12 12h7v1h-7zM21 12h1v1h-1zM23 12h1v1h-1zM25 12h3v1h-3zM0 13h1v1h-1zM2 13h3v1h-3zM7 13h4v1h-4zM19 13h2v1h-2zM22 13h1v1h-1zM24 13h1v1h-1zM26 13h3v1h-3zM0 14h2v1h-2zM6 14h3v1h-3zM10 14h1v1h-1zM12 14h1v1h-1zM14 14h5v1h-5zM20 14h3v1h-3zM24 14h1v1h-1zM0 15h1v1h-1zM2 15h1v1h-1zM5 15h1v1h-1zM9 15h1v1h-1zM11 15h1v1h-1zM14 15h3v1h-3zM18 15h1v1h-1zM21 15h1v1h-1zM23 15h2v1h-2zM27 15h1v1h-1zM1 16h3v1h-3zM6 16h2v1h-2zM9 16h1v1h-1zM11 16h3v1h-3zM15 16h1v1h-1zM17 16h2v1h-2zM20 16h2v1h-2zM23 16h1v1h-1zM25 16h4v1h-4zM0 17h3v1h-3zM4 17h2v1h-2zM7 17h4v1h-4zM12 17h1v1h-1zM14 17h1v1h-1zM16 17h1v1h-1zM19 17h1v1h-1zM22 17h1v1h-1zM24 17h1v1h-1zM28 17h1v1h-1zM0 18h1v1h-1zM4 18h6v1h-6zM11 18h1v1h-1zM13 18h3v1h-3zM17 18h2v1h-2zM21 18h3v1h-3zM25 18h1v1h-1zM0 19h1v1h-1zM3 19h1v1h-1zM12 19h1v1h-1zM18 19h1v1h-1zM23 19h2v1h-2zM27 19h1v1h-1zM0 20h1v1h-1zM2 20h1v1h-1zM5 20h3v1h-3zM9 20h1v1h-1zM13 20h1v1h-1zM15 20h1v1h-1zM17 20h11v1h-11zM8 21h1v1h-1zM12 21h1v1h-1zM14 21h1v1h-1zM16 21h1v1h-1zM19 21h2v1h-2zM24 21h2v1h-2zM28 21h1v1h-1zM0 22h7v1h-7zM9 22h1v1h-1zM11 22h1v1h-1zM15 22h2v1h-2zM18 22h3v1h-3zM22 22h1v1h-1zM24 22h4v1h-4zM0 23h1v1h-1zM6 23h1v1h-1zM8 23h3v1h-3zM12 23h1v1h-1zM18 23h1v1h-1zM20 23h1v1h-1zM24 23h1v1h-1zM27 23h2v1h-2zM0 24h1v1h-1zM2 24h3v1h-3zM6 24h1v1h-1zM8 24h2v1h-2zM11 24h1v1h-1zM15 24h1v1h-1zM17 24h2v1h-2zM20 24h9v1h-9zM0 25h1v1h-1zM2 25h3v1h-3zM6 25h1v1h-1zM8 25h1v1h-1zM11 25h1v1h-1zM16 25h1v1h-1zM19 25h2v1h-2zM23 25h1v1h-1zM26 25h3v1h-3zM0 26h1v1h-1zM2 26h3v1h-3zM6 26h1v1h-1zM8 26h3v1h-3zM12 26h1v1h-1zM15 26h2v1h-2zM19 26h1v1h-1zM21 26h2v1h-2zM24 26h2v1h-2zM27 26h1v1h-1zM0 27h1v1h-1zM6 27h1v1h-1zM9 27h2v1h-2zM12 27h1v1h-1zM14 27h1v1h-1zM19 27h2v1h-2zM23 27h1v1h-1zM27 27h1v1h-1zM0 28h7v1h-7zM8 28h1v1h-1zM10 28h2v1h-2zM15 28h4v1h-4zM21 28h1v1h-1zM23 28h4v1h-4z" }
        };

        /// <summary>QR-код из той же записи, что в Qwidamp («M x y h w v1 h-w z» — чёрные полоски).</summary>
        public static Bitmap QrImage(Wallet w, int scale)
        {
            const int quiet = 2;
            var side = (w.Size + quiet * 2) * scale;
            var bmp = new Bitmap(side, side);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.White);
                foreach (Match m in Regex.Matches(w.Qr, @"M(\d+) (\d+)h(\d+)"))
                {
                    var x = int.Parse(m.Groups[1].Value);
                    var y = int.Parse(m.Groups[2].Value);
                    var len = int.Parse(m.Groups[3].Value);
                    g.FillRectangle(Brushes.Black, (x + quiet) * scale, (y + quiet) * scale, len * scale, scale);
                }
            }
            return bmp;
        }
    }

    internal sealed class DonateForm : BaseForm
    {
        public DonateForm() : base("♥ Поддержать автора", 560, 470)
        {
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            var p = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, Padding = new Padding(14), WrapContents = false, AutoScroll = true };
            // «Qwidamp» в тексте — ссылка на проект
            var why = new LinkLabel { AutoSize = true, MaximumSize = new Size(520, 0), Text = Donate.Why };
            var at = Donate.Why.IndexOf("Qwidamp", StringComparison.Ordinal);
            if (at >= 0) why.LinkArea = new LinkArea(at, "Qwidamp".Length);
            else why.LinkArea = new LinkArea(0, 0);
            why.LinkClicked += (s, e) => Ui.OpenUrl(Donate.QwidampUrl);
            p.Controls.Add(why);
            p.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(520, 0), ForeColor = SystemColors.GrayText,
                Text = "Qwidamp — плеер Яндекс Музыки в интерфейсе Winamp для Android, Windows и браузеров." });
            var boosty = Btn("♥ Поддержать на Boosty", (s, e) => Ui.OpenUrl(Donate.Boosty));
            boosty.Font = Ui.Font(10f, FontStyle.Bold);
            boosty.Margin = new Padding(4, 12, 4, 12);
            p.Controls.Add(boosty);
            p.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(520, 0), ForeColor = SystemColors.GrayText,
                Text = "Или переводом USDT — наведите камеру кошелька на QR-код или скопируйте адрес:" });
            foreach (var w in Donate.Wallets)
            {
                var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 8, 0, 0) };
                row.Controls.Add(new PictureBox { Image = Donate.QrImage(w, 4), SizeMode = PictureBoxSizeMode.AutoSize });
                var col = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
                col.Controls.Add(new Label { AutoSize = true, Font = Ui.Font(9.5f, FontStyle.Bold),
                    Text = "USDT · " + w.Net + (w.Note == "" ? "" : "  (" + w.Note + ")") });
                col.Controls.Add(new TextBox { Text = w.Address, ReadOnly = true, Width = 330, Font = new Font("Consolas", 9f) });
                var addr = w.Address;
                col.Controls.Add(Btn("Скопировать адрес", (s, e) => { Clipboard.SetText(addr); Ui.Toast("Адрес " + w.Net + " скопирован"); }));
                row.Controls.Add(col);
                p.Controls.Add(row);
            }
            p.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(520, 0), ForeColor = Color.Firebrick, Margin = new Padding(4, 12, 4, 4),
                Text = "Отправляйте только USDT и только в той сети, чей адрес выбрали, — иначе перевод потеряется." });
            Controls.Add(p);
        }
    }
}
