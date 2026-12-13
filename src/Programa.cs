// Ponto de entrada. Argumentos: --autoteste [ip]  |  --captura arquivo.png [principal|tutorial|tela|controle]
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
    static class Programa
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        [STAThread]
        static int Main(string[] args)
        {
            try { if (Environment.OSVersion.Version.Major >= 6) SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            if (args.Length > 0 && args[0] == "--autoteste")
                return Autoteste.Rodar(args.Length > 1 ? args[1] : null);
            if (args.Length > 1 && args[0] == "--captura")
                return Captura.Salvar(args[1], args.Length > 2 ? args[2] : "principal");

            Application.Run(new Janela());
            return 0;
        }
    }
}
