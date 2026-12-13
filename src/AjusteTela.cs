// Janela "Ajustar imagem na TV": corrige imagem cortada nas bordas (overscan)
// usando "wm overscan" (Android 4.3 ate 10). Aplica na hora, enquanto o usuario olha a TV.
using System;
using System.Drawing;
using System.Windows.Forms;

namespace MxqOtimizador
{
    public class AjusteTela : Form
    {
        readonly Motor motor;            // null = modo demonstracao (captura de tela)
        readonly Action<string> log;
        int w = 1920, h = 1080, sdk = 24;
        bool carregando = true, suportado = true;
        NumericUpDown numLados, numVert;
        Label lblStatus;
        System.Windows.Forms.Timer espera;

        public AjusteTela(Motor m, Action<string> registrar)
        {
            motor = m; log = registrar ?? delegate { };
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "Ajustar imagem na TV";
            Font = new Font("Segoe UI", 9.75F);
            BackColor = Color.White;
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(18);

            int pl = 0, pv = 0;
            if (motor != null)
            {
                if (!motor.LerTela(out w, out h, out sdk, out pl, out pv)) { suportado = false; }
                else if (sdk >= 30) suportado = false;   // Android 11+ removeu o "wm overscan"
            }

            TableLayoutPanel t = new TableLayoutPanel();
            t.AutoSize = true; t.ColumnCount = 1; t.Dock = DockStyle.Fill;

            Label cab = new Label(); cab.AutoSize = true; cab.Font = new Font("Segoe UI Semibold", 12F);
            cab.Text = "Imagem cortada nas bordas da TV?"; cab.Margin = new Padding(0, 0, 0, 8);
            t.Controls.Add(cab);

            t.Controls.Add(Texto("Olhe para a TV e aumente as margens até enxergar as quatro bordas da tela inteiras " +
                                 "(a barra de cima, os cantos dos menus). Cada mudança é aplicada na hora. " +
                                 "O ajuste fica salvo mesmo depois de reiniciar a caixa.", Cores.Suave));

            TableLayoutPanel g = new TableLayoutPanel();
            g.AutoSize = true; g.ColumnCount = 3; g.Margin = new Padding(0, 10, 0, 6);
            numLados = Numero(pl); numVert = Numero(pv);
            g.Controls.Add(Rotulo("Laterais (esquerda e direita):"), 0, 0); g.Controls.Add(numLados, 1, 0); g.Controls.Add(Rotulo("%"), 2, 0);
            g.Controls.Add(Rotulo("Em cima e embaixo:"), 0, 1); g.Controls.Add(numVert, 1, 1); g.Controls.Add(Rotulo("%"), 2, 1);
            t.Controls.Add(g);

            lblStatus = Texto("", Cores.Texto);
            t.Controls.Add(lblStatus);

            t.Controls.Add(Texto("Este ajuste é feito na caixa e serve para qualquer TV ou monitor.", Cores.Texto));
            t.Controls.Add(Texto("Alternativa pela própria TV: muitas TVs cortam as bordas de propósito (overscan). " +
                                 "No menu Imagem > Formato/Tamanho da tela, procure a opção que mostra a imagem inteira. " +
                                 "O nome muda com a marca, por exemplo: \"Ajustar à tela\" ou \"Screen Fit\" (Samsung), " +
                                 "\"Just Scan\" (LG), \"Exibição completa\" ou \"Full Pixel\" (Sony), \"Sem escala\" ou \"Unscaled\" (Philips), " +
                                 "\"Ponto a ponto\" ou \"Dot by Dot\" (TCL, Semp, AOC e outras). " +
                                 "Se a TV tiver, use só uma das duas soluções: TV OU margens aqui.", Cores.AmareloTxt));

            FlowLayoutPanel bot = new FlowLayoutPanel();
            bot.AutoSize = true; bot.FlowDirection = FlowDirection.RightToLeft; bot.Dock = DockStyle.Fill; bot.Margin = new Padding(0, 12, 0, 0);
            Button fechar = Botao("Fechar", true); fechar.Click += delegate { Close(); };
            Button tirar = Botao("Sem margens (original)", false);
            tirar.Click += delegate { numLados.Value = 0; numVert.Value = 0; Aplicar(); };
            Button igual = Botao("Usar 3% nos dois", false);
            igual.Click += delegate { numLados.Value = 3; numVert.Value = 3; Aplicar(); };
            bot.Controls.Add(fechar); bot.Controls.Add(tirar); bot.Controls.Add(igual);
            t.Controls.Add(bot);
            Controls.Add(t);
            AcceptButton = fechar;

            espera = new System.Windows.Forms.Timer(); espera.Interval = 450;
            espera.Tick += delegate { espera.Stop(); Aplicar(); };

            if (!suportado)
            {
                numLados.Enabled = numVert.Enabled = tirar.Enabled = igual.Enabled = false;
                lblStatus.ForeColor = Cores.VermelhoTxt;
                lblStatus.Text = sdk >= 30
                    ? "Esta caixa tem Android 11 ou mais novo, que não permite ajustar as margens por aqui. Use a opção de formato da TV (dica abaixo) ou o menu Tela/Display da própria caixa."
                    : "Não consegui ler o tamanho da tela desta caixa. Use a opção de formato da TV (dica abaixo) ou o menu Tela/Display da própria caixa.";
            }
            else
            {
                lblStatus.Text = "Tela da caixa: " + w + " x " + h + "   •   margens atuais: " + pl + "% laterais, " + pv + "% em cima/embaixo";
                if (motor != null) motor.Shell("input keyevent KEYCODE_HOME", 10000);   // mostra a tela inicial para conferir as bordas
            }
            carregando = false;
        }

        void Aplicar()
        {
            if (carregando || !suportado) return;
            int l = (int)numLados.Value, v = (int)numVert.Value;
            if (motor == null) { lblStatus.Text = "Aplicado (demonstração): " + l + "% / " + v + "%"; return; }
            Cursor = Cursors.WaitCursor;
            string erro = motor.AplicarMargens(w, h, l, v);
            Cursor = Cursors.Default;
            if (erro.Length == 0)
            {
                lblStatus.ForeColor = Cores.VerdeTxt;
                lblStatus.Text = "Aplicado: " + l + "% nas laterais, " + v + "% em cima/embaixo. Confira na TV.";
                log("Imagem na TV: margens " + l + "% laterais, " + v + "% em cima/embaixo.");
            }
            else
            {
                lblStatus.ForeColor = Cores.VermelhoTxt;
                lblStatus.Text = "A caixa recusou o ajuste: " + erro;
                log("Imagem na TV: a caixa recusou o ajuste (" + erro + ").");
            }
        }

        NumericUpDown Numero(int valor)
        {
            NumericUpDown n = new NumericUpDown();
            n.Minimum = 0; n.Maximum = 15; n.Value = Math.Max(0, Math.Min(15, valor)); n.Width = 70;
            n.Margin = new Padding(8, 4, 4, 4); n.TextAlign = HorizontalAlignment.Center;
            n.ValueChanged += delegate { if (!carregando) { espera.Stop(); espera.Start(); } };
            return n;
        }

        static Label Rotulo(string s)
        {
            Label l = new Label(); l.Text = s; l.AutoSize = true; l.Anchor = AnchorStyles.Left; l.Margin = new Padding(0, 8, 0, 0);
            return l;
        }

        static Label Texto(string s, Color cor)
        {
            Label l = new Label(); l.Text = s; l.AutoSize = true; l.MaximumSize = new Size(540, 0);
            l.ForeColor = cor; l.Margin = new Padding(0, 4, 0, 6);
            return l;
        }

        static Button Botao(string texto, bool principal)
        {
            Button b = new Button();
            b.Text = texto; b.AutoSize = true; b.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            b.Padding = new Padding(10, 3, 10, 3); b.Margin = new Padding(8, 3, 0, 3);
            b.FlatStyle = FlatStyle.Flat; b.Cursor = Cursors.Hand; b.UseVisualStyleBackColor = false;
            b.BackColor = principal ? Cores.Azul : Color.White;
            b.ForeColor = principal ? Color.White : Cores.Texto;
            b.FlatAppearance.BorderColor = principal ? Cores.AzulEscuro : Color.FromArgb(209, 213, 219);
            return b;
        }
    }
}
