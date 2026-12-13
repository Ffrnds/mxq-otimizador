// Janela "Corrigir controle da TV": a TV manda comandos para a caixa por
// infravermelho (a caixa "escuta" o controle da TV) ou por HDMI-CEC.
// Escolhe a marca, detecta o controle e desativa so o mapa em conflito (reversivel).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace MxqOtimizador
{
    public class ControleTv : Form
    {
        readonly Motor motor;           // null = demonstracao (captura de tela)
        readonly bool root;
        readonly Action<string> log;
        ComboBox cmbMarca;
        Label lblMarca, lblStatus, lblCec;
        Button btnDetectar, btnConhecido, btnDesfazer, btnCecOff, btnCecOn, btnFechar;
        bool ocupado;

        public ControleTv(Motor m, bool temRoot, Action<string> registrar)
        {
            motor = m; root = temRoot || m == null; log = registrar ?? delegate { };
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "Corrigir controle da TV";
            Font = new Font("Segoe UI", 9.75F);
            BackColor = Color.White;
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(18);

            TableLayoutPanel t = new TableLayoutPanel();
            t.AutoSize = true; t.ColumnCount = 1; t.Dock = DockStyle.Fill;

            Label cab = new Label(); cab.AutoSize = true; cab.Font = new Font("Segoe UI Semibold", 12F);
            cab.Text = "O controle da TV mexe na caixa?"; cab.Margin = new Padding(0, 0, 0, 8);
            t.Controls.Add(cab);
            t.Controls.Add(Texto("Ex.: o volume da TV avança ou volta o vídeo. A caixa está recebendo comandos da TV, " +
                                 "por infravermelho ou pelo cabo HDMI (CEC). Escolha a marca e siga os passos.", Cores.Suave));

            FlowLayoutPanel lm = Linha();
            Label r = new Label(); r.Text = "Marca da TV:"; r.AutoSize = true; r.Margin = new Padding(0, 7, 8, 0);
            cmbMarca = new ComboBox(); cmbMarca.DropDownStyle = ComboBoxStyle.DropDownList; cmbMarca.Width = 240;
            foreach (Regras.MarcaTv mt in Regras.MARCAS) cmbMarca.Items.Add(mt);
            lm.Controls.Add(r); lm.Controls.Add(cmbMarca);
            t.Controls.Add(lm);
            lblMarca = Texto("", Cores.Suave);
            t.Controls.Add(lblMarca);

            t.Controls.Add(Titulo("1   Infravermelho (o caso mais comum)"));
            t.Controls.Add(Texto("Clique em \"Detectar pelo controle\" e, logo em seguida, aperte VOLUME + no controle DA TV, " +
                                 "apontado para a caixa, 2 ou 3 vezes. O programa descobre qual mapa da caixa reage a ele " +
                                 "e desativa só esse mapa (fica guardado, dá para desfazer).", Cores.Texto));
            FlowLayoutPanel b1 = Linha();
            btnDetectar = Botao("Detectar pelo controle", true); btnDetectar.Click += delegate { Detectar(); };
            btnConhecido = Botao("Usar mapa conhecido da marca", false); btnConhecido.Click += delegate { UsarConhecido(); };
            btnDesfazer = Botao("Desfazer (voltar mapas)", false); btnDesfazer.Click += delegate { Desfazer(); };
            b1.Controls.Add(btnDetectar); b1.Controls.Add(btnConhecido); b1.Controls.Add(btnDesfazer);
            t.Controls.Add(b1);

            t.Controls.Add(Titulo("2   HDMI-CEC (se ainda continuar)"));
            lblCec = Texto("", Cores.Texto);
            t.Controls.Add(lblCec);
            FlowLayoutPanel b2 = Linha();
            btnCecOff = Botao("Desligar CEC na caixa", false); btnCecOff.Click += delegate { Cec(false); };
            btnCecOn = Botao("Religar CEC na caixa", false); btnCecOn.Click += delegate { Cec(true); };
            b2.Controls.Add(btnCecOff); b2.Controls.Add(btnCecOn);
            t.Controls.Add(b2);

            lblStatus = Texto("", Cores.Texto); lblStatus.Font = new Font("Segoe UI Semibold", 9.75F);
            lblStatus.Margin = new Padding(0, 12, 0, 4);
            t.Controls.Add(lblStatus);

            FlowLayoutPanel bf = new FlowLayoutPanel();
            bf.AutoSize = true; bf.FlowDirection = FlowDirection.RightToLeft; bf.Dock = DockStyle.Fill; bf.Margin = new Padding(0, 6, 0, 0);
            btnFechar = Botao("Fechar", true); btnFechar.Click += delegate { Close(); };
            bf.Controls.Add(btnFechar);
            t.Controls.Add(bf);
            Controls.Add(t);

            cmbMarca.SelectedIndexChanged += delegate { MostrarMarca(); };
            cmbMarca.SelectedIndex = 0;
            if (!root) Status("Esta caixa está sem root: dá para desligar o CEC, mas não para mexer nos mapas do controle.", Cores.AmareloTxt);
            FormClosing += (s, e) => { if (ocupado) e.Cancel = true; };
            Estado();
        }

        Regras.MarcaTv Marca { get { return (Regras.MarcaTv)cmbMarca.SelectedItem; } }

        void MostrarMarca()
        {
            Regras.MarcaTv m = Marca;
            string ir = m.IrConhecido.Length > 0
                ? "Infravermelho: mapa conhecido para " + m.Nome + " (customer_ir_" + m.IrConhecido + "). "
                : "Infravermelho: use a detecção pelo controle. ";
            lblMarca.Text = ir + m.Obs;
            lblCec.Text = "Nas TVs " + m.Nome + " o CEC se chama \"" + m.Cec + "\". Desligue essa opção no menu da TV " +
                          "(geralmente em Configurações > Geral, Conexões ou Entradas) OU desligue o CEC na caixa pelo botão abaixo. " +
                          "Sem CEC, a TV deixa de ligar/desligar junto com a caixa.";
            Estado();
        }

        void Estado()
        {
            bool livre = !ocupado;
            cmbMarca.Enabled = livre;
            btnDetectar.Enabled = livre && root;
            btnConhecido.Enabled = livre && root && Marca != null && Marca.IrConhecido.Length > 0;
            btnDesfazer.Enabled = livre && root;
            btnCecOff.Enabled = btnCecOn.Enabled = livre;
            btnFechar.Enabled = livre;
            Cursor = livre ? Cursors.Default : Cursors.WaitCursor;
        }

        void Status(string s, Color cor) { lblStatus.Text = s; lblStatus.ForeColor = cor; }

        // ---------- infravermelho ----------
        void Detectar()
        {
            if (motor == null) { Status("Demonstração: aperte VOLUME + no controle da TV...", Cores.Azul); return; }
            ocupado = true; Estado();
            Status("Aperte agora VOLUME + no controle DA TV, apontado para a caixa (2 ou 3 vezes)...  (até 15 s)", Cores.Azul);
            Thread th = new Thread(delegate ()
            {
                string disp = "", erro = ""; List<string> ends = new List<string>(); string mapa = "", endMapa = "";
                try
                {
                    disp = motor.AcharDispositivoIr();
                    if (disp.Length == 0) erro = "sem_receptor";
                    else
                    {
                        ends = motor.CapturarIr(disp, 15);
                        foreach (string a in ends)
                        {
                            string f = motor.AcharMapaIr(a);
                            if (f.Length > 0) { mapa = f; endMapa = a; break; }
                        }
                    }
                }
                catch (Exception ex) { erro = ex.Message; }
                BeginInvoke((MethodInvoker)delegate { FimDeteccao(erro, ends, mapa, endMapa); });
            });
            th.IsBackground = true; th.Start();
        }

        void FimDeteccao(string erro, List<string> ends, string mapa, string endMapa)
        {
            ocupado = false; Estado();
            if (erro == "sem_receptor")
            { Status("Não encontrei o receptor infravermelho desta caixa. Tente o passo 2 (CEC).", Cores.VermelhoTxt); log("Controle: receptor infravermelho não encontrado."); return; }
            if (erro.Length > 0) { Status("Erro: " + erro, Cores.VermelhoTxt); return; }
            if (ends.Count == 0)
            { Status("Nenhum sinal chegou. Aponte o controle da TV para a caixa e tente de novo.", Cores.AmareloTxt); return; }
            log("Controle: códigos recebidos com endereço " + string.Join(", ", ends.ToArray()) + ".");
            if (mapa.Length == 0)
            {
                Status("A caixa recebeu o controle (endereço " + ends[0] + "), mas não tem mapa para ele, então o infravermelho " +
                       "não é o problema. Veja o passo 2 (CEC).", Cores.AmareloTxt);
                return;
            }
            Aplicar(mapa, endMapa);
        }

        void UsarConhecido()
        {
            if (motor == null) return;
            string end = Marca.IrConhecido;
            string f = motor.AcharMapaIr(end);
            if (f.Length == 0)
            {
                Status("Esta caixa não tem o mapa do controle " + Marca.Nome + " (" + end + ") ativo: ou já foi corrigido, " +
                       "ou o conflito é outro. Use a detecção ou o passo 2 (CEC).", Cores.AmareloTxt);
                return;
            }
            Aplicar(f, end);
        }

        void Aplicar(string mapa, string end)
        {
            if (MessageBox.Show(this, "O controle da TV corresponde ao mapa \"customer_ir_" + end + "\" da caixa.\r\n\r\n" +
                    "Desativar esse mapa? Ele é só renomeado (fica guardado) e dá para desfazer.",
                    "Corrigir controle", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            string msg;
            if (!motor.DesativarMapaIr(mapa, out msg))
            { Status("Não deu para desativar: " + msg, Cores.VermelhoTxt); log("Controle: falha ao desativar " + mapa + " (" + msg + ")."); return; }
            bool recarregou = motor.ReiniciarIr();
            log("Controle: mapa " + mapa + " desativado (guardado como .bak).");
            if (!recarregou)
            {
                Status("Mapa desativado. Reinicie a caixa para valer, e depois teste os dois controles. " +
                       "Se o controle da caixa parar, conecte de novo e clique em Desfazer.", Cores.VerdeTxt);
                return;
            }
            DialogResult r = MessageBox.Show(this,
                "Teste agora, com os dois controles:\r\n\r\n" +
                "1) O volume do controle da TV parou de mexer no vídeo?\r\n" +
                "2) O controle DA CAIXA continua funcionando normalmente?\r\n\r\n" +
                "Sim = os dois estão certos (mantém).\r\nNão = algo ficou errado (desfaz na hora).",
                "Testar os controles", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (r == DialogResult.Yes)
            { Status("Pronto: o controle da TV não mexe mais na caixa.", Cores.VerdeTxt); log("Controle: correção confirmada pelo usuário."); }
            else
            {
                motor.RestaurarMapaIr(mapa); motor.ReiniciarIr();
                Status("Desfeito: o mapa voltou. Tente o passo 2 (CEC).", Cores.AmareloTxt);
                log("Controle: correção desfeita a pedido do usuário.");
            }
        }

        void Desfazer()
        {
            if (motor == null) return;
            int n = motor.RestaurarTodosMapasIr();
            if (n > 0) motor.ReiniciarIr();
            Status(n > 0 ? n + " mapa(s) de controle voltaram ao normal." : "Nenhum mapa desativado para voltar.", Cores.Texto);
            log("Controle: " + n + " mapa(s) restaurado(s).");
        }

        // ---------- HDMI-CEC ----------
        void Cec(bool ligar)
        {
            if (motor == null) return;
            motor.DefinirCec(ligar);
            Status(ligar ? "CEC religado na caixa." : "CEC desligado na caixa. Teste o controle da TV de novo.", Cores.VerdeTxt);
            log("Controle: HDMI-CEC " + (ligar ? "religado" : "desligado") + " na caixa.");
        }

        // ---------- pecas ----------
        static FlowLayoutPanel Linha()
        {
            FlowLayoutPanel f = new FlowLayoutPanel(); f.AutoSize = true; f.WrapContents = true; f.Margin = new Padding(0, 2, 0, 4);
            return f;
        }
        static Label Titulo(string s)
        {
            Label l = new Label(); l.Text = s; l.AutoSize = true; l.Font = new Font("Segoe UI Semibold", 10.5F);
            l.ForeColor = Cores.Texto; l.Margin = new Padding(0, 12, 0, 2);
            return l;
        }
        static Label Texto(string s, Color cor)
        {
            Label l = new Label(); l.Text = s; l.AutoSize = true; l.MaximumSize = new Size(600, 0);
            l.ForeColor = cor; l.Margin = new Padding(0, 4, 0, 6);
            return l;
        }
        static Button Botao(string texto, bool principal)
        {
            Button b = new Button();
            b.Text = texto; b.AutoSize = true; b.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            b.Padding = new Padding(10, 3, 10, 3); b.Margin = new Padding(0, 3, 8, 3);
            b.FlatStyle = FlatStyle.Flat; b.Cursor = Cursors.Hand; b.UseVisualStyleBackColor = false;
            b.BackColor = principal ? Cores.Azul : Color.White;
            b.ForeColor = principal ? Color.White : Cores.Texto;
            b.FlatAppearance.BorderColor = principal ? Cores.AzulEscuro : Color.FromArgb(209, 213, 219);
            return b;
        }
    }
}
