// Gera imagens das janelas (usado para a documentacao).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace MxqOtimizador
{
    // Desenha a janela com dados de exemplo (para conferir o visual sem conectar).
    static class Captura
    {
        [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);

        public static int Salvar(string arquivo, string qual)
        {
            Form f = qual == "tutorial" ? (Form)new Tutorial("porta") : qual == "tela" ? (Form)new AjusteTela(null, null) : qual == "controle" ? (Form)new ControleTv(null, true, null) : new Janela();
            f.StartPosition = FormStartPosition.Manual;
            f.Location = new Point(-6000, -6000);
            f.ShowInTaskbar = false;
            f.Show();
            if (f is Janela) ((Janela)f).Demonstracao();
            for (int i = 0; i < 30; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
            using (Bitmap b = new Bitmap(f.Width, f.Height))
            {
                using (Graphics g = Graphics.FromImage(b))
                {
                    IntPtr hdc = g.GetHdc();
                    bool ok = PrintWindow(f.Handle, hdc, 2);   // 2 = PW_RENDERFULLCONTENT (desenho real do Windows)
                    g.ReleaseHdc(hdc);
                    if (!ok) f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height));
                }
                b.Save(arquivo, ImageFormat.Png);
            }
            f.Close();
            return 0;
        }
    }
}
