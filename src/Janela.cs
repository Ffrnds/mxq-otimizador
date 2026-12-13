// Janela principal: conexao, lista de apps, opcoes e execucao.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace MxqOtimizador
{
    public class Janela : Form
    {
        readonly string AppDir;
        readonly string PastaDados;   // onde ficam backups e registros
        readonly Motor motor;
        bool conectado, root, ocupado;
        string arquivoLog;

        // controles
        ComboBox cmbIp;
        Button btnProcurar, btnConectar, btnVerificar, btnPadrao, btnManterTodos, btnZerar, btnExecutar, btnIr, btnPasta, btnTela;
        Label lblStatus, lblInfo, lblHw, lblResumo;
        DataGridView grade;
        CheckBox chkBackup, chkAnim, chkSistema, chkLauncher, chkVigia;
        TextBox txtLog;
        ProgressBar barra;
        FlowLayoutPanel painelProg;
        Label lblProg;
        System.Windows.Forms.Timer relogio;
        string etapaTxt = "";
        DateTime inicioProg;
        ToolStripStatusLabel rodape;
        ToolTip dicas = new ToolTip();

        public Janela()
        {
            AppDir = Path.GetDirectoryName(Application.ExecutablePath);
            PastaDados = EscolherPastaDados();
            motor = new Motor(Path.Combine(AppDir, "adb.exe"));
            motor.Log = Log;
            arquivoLog = Path.Combine(Path.Combine(PastaDados, "registros"), "registro_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".txt");

            SuspendLayout();
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "MXQ Otimizador " + Versao.Texto + "  —  limpeza e otimização de TV box Android pela rede";
            Font = new Font("Segoe UI", 9.75F);
            BackColor = Cores.Fundo;
            ForeColor = Cores.Texto;
            ClientSize = new Size(920, 760);
            MinimumSize = new Size(760, 560);
            StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            dicas.AutoPopDelay = 15000;

            MontarTela();
            ResumeLayout(false);
            PerformLayout();

            AtualizarEstado();
            Load += delegate { CaberNaTela(); Iniciar(); };
            FormClosing += delegate (object s, FormClosingEventArgs e)
            {
                if (ocupado && MessageBox.Show(this, "Uma operação está em andamento. Fechar mesmo assim pode deixar a limpeza pela metade.\r\n\r\nFechar?",
                    "MXQ Otimizador", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) e.Cancel = true;
            };
        }

        // ================= montagem da tela =================
        void MontarTela()
        {
            TableLayoutPanel raiz = new TableLayoutPanel();
            raiz.Dock = DockStyle.Fill; raiz.Padding = new Padding(12, 8, 12, 6);
            raiz.ColumnCount = 1; raiz.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            raiz.RowCount = 4;
            raiz.RowStyles.Add(new RowStyle(SizeType.AutoSize));       // 1 conexao
            raiz.RowStyles.Add(new RowStyle(SizeType.Percent, 100));   // 2 varredura (cresce)
            raiz.RowStyles.Add(new RowStyle(SizeType.AutoSize));       // 3 opcoes
            raiz.RowStyles.Add(new RowStyle(SizeType.Absolute, 195));  // 4 executar

            raiz.Controls.Add(MontarConexao(), 0, 0);
            raiz.Controls.Add(MontarVarredura(), 0, 1);
            raiz.Controls.Add(MontarOpcoes(), 0, 2);
            raiz.Controls.Add(MontarExecutar(), 0, 3);

            StatusStrip st = new StatusStrip(); st.SizingGrip = true; st.BackColor = Color.White;
            rodape = new ToolStripStatusLabel("Pronto."); rodape.Spring = true; rodape.TextAlign = ContentAlignment.MiddleLeft;
            st.Items.Add(rodape);

            Controls.Add(raiz);
            Controls.Add(st);
        }

        Control MontarConexao()
        {
            GroupBox g = Grupo("1  Conexão com a caixa");
            TableLayoutPanel t = Tabela(1, 3);

            FlowLayoutPanel linha = Fluxo();
            Label l = new Label(); l.Text = "IP da MXQ:"; l.AutoSize = true; l.Margin = new Padding(0, 8, 6, 0);
            cmbIp = new ComboBox(); cmbIp.Width = 190; cmbIp.DropDownStyle = ComboBoxStyle.DropDown; cmbIp.Margin = new Padding(0, 4, 10, 4);
            cmbIp.KeyDown += delegate (object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter && !conectado) { e.SuppressKeyPress = true; Conectar(); } };
            dicas.SetToolTip(cmbIp, "Ex.: 192.168.0.50  (a porta 5555 é usada se você não informar outra)");
            btnProcurar = Botao("Procurar na rede", false); btnProcurar.Click += delegate { Procurar(); };
            dicas.SetToolTip(btnProcurar, "Procura caixas com a conexão (ADB) aberta na mesma rede do PC.");
            btnConectar = Botao("Conectar", true); btnConectar.Click += delegate { if (conectado) Desconectar(); else Conectar(); };
            lblStatus = new Label(); lblStatus.AutoSize = true; lblStatus.Padding = new Padding(10, 4, 10, 4);
            lblStatus.Margin = new Padding(8, 5, 0, 0); lblStatus.Font = new Font("Segoe UI Semibold", 9.75F);
            linha.Controls.Add(l); linha.Controls.Add(cmbIp); linha.Controls.Add(btnProcurar); linha.Controls.Add(btnConectar); linha.Controls.Add(lblStatus);
            t.Controls.Add(linha, 0, 0);

            lblInfo = Texto("Ligue a caixa na mesma rede do PC, clique em Procurar na rede e depois em Conectar.");
            t.Controls.Add(lblInfo, 0, 1);
            lblHw = Texto(""); lblHw.ForeColor = Cores.Texto; lblHw.Visible = false;
            t.Controls.Add(lblHw, 0, 2);
            // textos longos quebram linha na largura disponivel (em vez de sumir pela direita)
            t.SizeChanged += delegate
            {
                int w = Math.Max(200, t.ClientSize.Width - 8);
                lblInfo.MaximumSize = new Size(w, 0); lblHw.MaximumSize = new Size(w, 0);
            };

            g.Controls.Add(t);
            return g;
        }

        Control MontarVarredura()
        {
            GroupBox g = Grupo("2  Aplicativos da caixa");
            g.AutoSize = false;
            TableLayoutPanel t = Tabela(1, 3);
            t.AutoSize = false;
            t.RowStyles[2] = new RowStyle(SizeType.Percent, 100);

            FlowLayoutPanel linha = Fluxo();
            btnVerificar = Botao("Verificar aparelho", true); btnVerificar.Click += delegate { Varrer(); };
            dicas.SetToolTip(btnVerificar, "Lê os aplicativos instalados e classifica cada um. Não altera nada.");
            btnPadrao = Botao("Seleção recomendada", false); btnPadrao.Click += delegate { AplicarSelecao(0); };
            dicas.SetToolTip(btnPadrao, "Remove malware e suspeitos; mantém o resto.");
            btnManterTodos = Botao("Manter todos", false); btnManterTodos.Click += delegate { AplicarSelecao(1); };
            dicas.SetToolTip(btnManterTodos, "Marca todos como manter (nenhum app será removido).");
            btnZerar = Botao("Remover todos (zerar)", false); btnZerar.ForeColor = Cores.VermelhoTxt; btnZerar.Click += delegate { AplicarSelecao(2); };
            dicas.SetToolTip(btnZerar, "Marca TODOS os apps instalados para remover (deixa a caixa zerada). O Android em si não é tocado.");
            lblResumo = new Label(); lblResumo.AutoSize = true; lblResumo.Margin = new Padding(10, 9, 0, 0); lblResumo.ForeColor = Cores.Suave;
            linha.Controls.Add(btnVerificar); linha.Controls.Add(btnPadrao); linha.Controls.Add(btnManterTodos); linha.Controls.Add(btnZerar); linha.Controls.Add(lblResumo);
            t.Controls.Add(linha, 0, 0);

            FlowLayoutPanel leg = Fluxo();
            leg.Controls.Add(Selo("Malware: sai", Cores.VermelhoFundo, Cores.VermelhoTxt));
            leg.Controls.Add(Selo("Suspeito: sai", Cores.LaranjaFundo, Cores.LaranjaTxt));
            leg.Controls.Add(Selo("App comum: você decide", Cores.AmareloFundo, Cores.AmareloTxt));
            Label dica = new Label(); dica.AutoSize = true; dica.ForeColor = Cores.Suave; dica.Margin = new Padding(8, 6, 0, 0);
            dica.Text = "Caixa marcada = manter. Desmarque o que quiser remover.";
            leg.Controls.Add(dica);
            t.Controls.Add(leg, 0, 1);

            grade = new DataGridView();
            grade.Dock = DockStyle.Fill; grade.Margin = new Padding(0, 6, 0, 0);
            grade.AllowUserToAddRows = false; grade.AllowUserToDeleteRows = false; grade.AllowUserToResizeRows = false;
            grade.RowHeadersVisible = false; grade.SelectionMode = DataGridViewSelectionMode.FullRowSelect; grade.MultiSelect = false;
            grade.BackgroundColor = Color.White; grade.BorderStyle = BorderStyle.FixedSingle; grade.GridColor = Color.FromArgb(229, 231, 235);
            grade.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            grade.EnableHeadersVisualStyles = false;
            grade.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(249, 250, 251);
            grade.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI Semibold", 9.5F);
            grade.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.FromArgb(249, 250, 251);
            grade.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            grade.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            grade.DefaultCellStyle.SelectionBackColor = Color.FromArgb(219, 234, 254);
            grade.DefaultCellStyle.SelectionForeColor = Cores.Texto;
            grade.DefaultCellStyle.Padding = new Padding(2, 4, 2, 4);
            // altura da linha acompanha a fonte e a escala da tela (nao corta g, j, p, y)
            grade.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
            grade.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            DataGridViewCheckBoxColumn cManter = new DataGridViewCheckBoxColumn();
            cManter.HeaderText = "Manter"; cManter.AutoSizeMode = DataGridViewAutoSizeColumnMode.ColumnHeader;
            cManter.SortMode = DataGridViewColumnSortMode.NotSortable;
            grade.Columns.Add(cManter);
            grade.Columns.Add(Coluna("Aplicativo", 16));
            grade.Columns.Add(Coluna("Pacote", 24));
            grade.Columns.Add(Coluna("Tipo", 8));
            grade.Columns.Add(Coluna("Estado", 9));
            grade.Columns.Add(Coluna("Classificação", 11));
            DataGridViewTextBoxColumn cMotivo = Coluna("O que é / por quê", 40);
            cMotivo.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            cMotivo.DefaultCellStyle.Font = new Font("Segoe UI", 8.75F);
            grade.Columns.Add(cMotivo);
            grade.CurrentCellDirtyStateChanged += delegate { if (grade.IsCurrentCellDirty) grade.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            grade.CellValueChanged += delegate { AtualizarResumo(); };
            grade.DataError += delegate (object s, DataGridViewDataErrorEventArgs e) { e.ThrowException = false; };
            t.Controls.Add(grade, 0, 2);

            g.Controls.Add(t);
            return g;
        }

        Control MontarOpcoes()
        {
            GroupBox g = Grupo("3  Opções");
            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Fill; t.AutoSize = true; t.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            t.ColumnCount = 3; t.RowCount = 2;
            for (int i = 0; i < 3; i++) t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3f));
            for (int i = 0; i < 2; i++) t.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            chkBackup = Opcao("Backup antes (APKs + dados)", true,
                "Copia para o PC os apps que vão sair (e o UniTV), antes de mexer em qualquer coisa.");
            chkAnim = Opcao("Reduzir animações", true, "Deixa menus mais rápidos. Reversível.");
            chkLauncher = Opcao("Instalar Launcher Leve", true,
                "Tela inicial leve, sem serviços em segundo plano. O launcher antigo é desativado, não apagado.");
            chkVigia = Opcao("Limpeza automática no boot", true,
                "A cada 5 min confere a caixa; limpa cache se o disco encher e fecha apps parados se faltar RAM.");
            chkSistema = Opcao("Desativar apps de sistema inúteis", false,
                "Desativa ferramentas de fábrica, teclado japonês, galeria, música etc. Reversível (pm enable).");
            t.Controls.Add(chkBackup, 0, 0); t.Controls.Add(chkAnim, 1, 0); t.Controls.Add(chkLauncher, 2, 0);
            t.Controls.Add(chkVigia, 0, 1); t.Controls.Add(chkSistema, 1, 1);
            g.Controls.Add(t);
            return g;
        }

        Control MontarExecutar()
        {
            GroupBox g = Grupo("4  Executar");
            g.AutoSize = false;
            TableLayoutPanel t = Tabela(1, 3);
            t.AutoSize = false;
            t.RowStyles[2] = new RowStyle(SizeType.Percent, 100);

            FlowLayoutPanel linha = Fluxo();
            btnExecutar = Botao("Executar limpeza", true);
            btnExecutar.Font = new Font("Segoe UI Semibold", 10.5F); btnExecutar.Padding = new Padding(14, 4, 14, 4);
            btnExecutar.Click += delegate { Executar(); };
            btnTela = Botao("Ajustar imagem na TV", false); btnTela.Click += delegate { AjustarTela(); };
            btnIr = Botao("Corrigir controle da TV", false); btnIr.Click += delegate { ExplicarIr(); };
            btnPasta = Botao("Abrir pasta de backups", false); btnPasta.Click += delegate { AbrirPasta(Path.Combine(PastaDados, "backups")); };
            linha.Controls.Add(btnExecutar); linha.Controls.Add(btnTela); linha.Controls.Add(btnIr); linha.Controls.Add(btnPasta);
            t.Controls.Add(linha, 0, 0);

            // linha de andamento (aparece so enquanto algo roda)
            painelProg = Fluxo(); painelProg.WrapContents = false; painelProg.Visible = false; painelProg.Margin = new Padding(0, 6, 0, 0);
            barra = new ProgressBar(); barra.Width = 320; barra.Height = 20; barra.Margin = new Padding(0, 2, 12, 0);
            lblProg = new Label(); lblProg.AutoSize = true; lblProg.Margin = new Padding(0, 3, 0, 0);
            lblProg.Font = new Font("Segoe UI Semibold", 9.75F); lblProg.ForeColor = Cores.Azul;
            painelProg.Controls.Add(barra); painelProg.Controls.Add(lblProg);
            t.Controls.Add(painelProg, 0, 1);
            relogio = new System.Windows.Forms.Timer(); relogio.Interval = 1000; relogio.Tick += delegate { MostrarProgresso(); };

            txtLog = new TextBox(); txtLog.Multiline = true; txtLog.ReadOnly = true; txtLog.ScrollBars = ScrollBars.Vertical;
            txtLog.Dock = DockStyle.Fill; txtLog.Margin = new Padding(0, 6, 0, 0);
            txtLog.BackColor = Color.FromArgb(17, 24, 39); txtLog.ForeColor = Color.FromArgb(229, 231, 235);
            txtLog.Font = new Font("Consolas", 9.5F); txtLog.BorderStyle = BorderStyle.None;
            t.Controls.Add(txtLog, 0, 2);

            g.Controls.Add(t);
            return g;
        }

        // ================= peças de interface =================
        GroupBox Grupo(string titulo)
        {
            GroupBox g = new GroupBox();
            g.Text = titulo; g.Dock = DockStyle.Fill; g.AutoSize = true; g.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            g.Padding = new Padding(10, 6, 10, 10); g.Margin = new Padding(0, 6, 0, 0);
            g.Font = new Font("Segoe UI Semibold", 10F); g.ForeColor = Cores.Texto;
            return g;
        }
        TableLayoutPanel Tabela(int cols, int linhas)
        {
            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Fill; t.AutoSize = true; t.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            t.ColumnCount = cols; t.RowCount = linhas;
            for (int i = 0; i < cols; i++) t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / cols));
            for (int i = 0; i < linhas; i++) t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.Font = new Font("Segoe UI", 9.75F);
            return t;
        }
        FlowLayoutPanel Fluxo()
        {
            FlowLayoutPanel f = new FlowLayoutPanel();
            f.Dock = DockStyle.Fill; f.AutoSize = true; f.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            f.WrapContents = true; f.Margin = new Padding(0); f.Font = new Font("Segoe UI", 9.75F);
            return f;
        }
        Button Botao(string texto, bool principal)
        {
            Button b = new Button();
            b.Text = texto; b.AutoSize = true; b.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            b.Padding = new Padding(10, 3, 10, 3); b.Margin = new Padding(0, 3, 8, 3);
            b.FlatStyle = FlatStyle.Flat; b.Cursor = Cursors.Hand; b.UseVisualStyleBackColor = false;
            if (principal)
            {
                b.BackColor = Cores.Azul; b.ForeColor = Color.White;
                b.FlatAppearance.BorderColor = Cores.AzulEscuro; b.FlatAppearance.MouseOverBackColor = Cores.AzulEscuro;
            }
            else
            {
                b.BackColor = Color.White; b.ForeColor = Cores.Texto;
                b.FlatAppearance.BorderColor = Color.FromArgb(209, 213, 219); b.FlatAppearance.MouseOverBackColor = Color.FromArgb(243, 244, 246);
            }
            b.EnabledChanged += delegate
            {
                if (principal) { b.BackColor = b.Enabled ? Cores.Azul : Color.FromArgb(191, 207, 245); }
                else b.ForeColor = b.Enabled ? Cores.Texto : Color.FromArgb(156, 163, 175);
            };
            return b;
        }
        Label Texto(string s)
        {
            Label l = new Label(); l.Text = s; l.AutoSize = true; l.ForeColor = Cores.Suave;
            l.Margin = new Padding(0, 6, 0, 0); l.MaximumSize = new Size(700, 0);
            return l;
        }
        Label Selo(string s, Color fundo, Color texto)
        {
            Label l = new Label(); l.Text = s; l.AutoSize = true; l.BackColor = fundo; l.ForeColor = texto;
            l.Padding = new Padding(8, 3, 8, 3); l.Margin = new Padding(0, 4, 8, 0); l.Font = new Font("Segoe UI Semibold", 9F);
            return l;
        }
        CheckBox Opcao(string s, bool v, string dica)
        {
            CheckBox c = new CheckBox(); c.Text = s; c.Checked = v; c.AutoSize = true; c.Margin = new Padding(0, 5, 12, 3);
            c.Font = new Font("Segoe UI", 9.75F); dicas.SetToolTip(c, dica);
            return c;
        }
        DataGridViewTextBoxColumn Coluna(string titulo, float peso)
        {
            DataGridViewTextBoxColumn c = new DataGridViewTextBoxColumn();
            c.HeaderText = titulo; c.ReadOnly = true; c.FillWeight = peso; c.SortMode = DataGridViewColumnSortMode.NotSortable;
            return c;
        }

        // ================= estado / registro =================
        /// <summary>Em telas pequenas ou com escala alta, a janela nunca passa da area util da tela.</summary>
        void CaberNaTela()
        {
            Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
            if (Location.X < -1000) return;   // janela de captura (fora da tela): nao mexe
            int w = Math.Min(Width, area.Width), h = Math.Min(Height, area.Height);
            if (MinimumSize.Width > area.Width || MinimumSize.Height > area.Height)
                MinimumSize = new Size(Math.Min(MinimumSize.Width, area.Width), Math.Min(MinimumSize.Height, area.Height));
            Bounds = new Rectangle(area.X + (area.Width - w) / 2, area.Y + (area.Height - h) / 2, w, h);
        }

        void Iniciar()
        {
            Log("MXQ Otimizador " + Versao.Texto + " iniciado. Este registro também é salvo na pasta 'registros'.");
            Log("Regras: " + Regras.FonteRegras + " (" + Regras.MALWARE.Length + " malware, " + Regras.DESCRICOES.Count + " apps descritos).");
            foreach (string av in Regras.AvisosRegras) Log("  Aviso nas regras: " + av);
            if (!File.Exists(motor.Adb))
            {
                Log("ERRO: adb.exe não está na pasta do programa. Mantenha todos os arquivos juntos.");
                MessageBox.Show(this, "O arquivo adb.exe não foi encontrado ao lado do programa.\r\n\r\nMantenha todos os arquivos da pasta juntos (não copie só o .exe).",
                    "MXQ Otimizador", MessageBoxButtons.OK, MessageBoxIcon.Error);
                btnProcurar.Enabled = btnConectar.Enabled = false;
                return;
            }
            string cfg = Path.Combine(PastaDados, "ultimo_ip.txt");
            try { if (File.Exists(cfg)) cmbIp.Text = File.ReadAllText(cfg).Trim(); } catch { }
            Thread t = new Thread(delegate () { motor.IniciarServidor(); });
            t.IsBackground = true; t.Start();
        }

        void Log(string s)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { try { BeginInvoke((MethodInvoker)delegate { Log(s); }); } catch { } return; }
            string linha = DateTime.Now.ToString("HH:mm:ss") + "  " + s;
            txtLog.AppendText(linha + "\r\n");
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(arquivoLog));
                File.AppendAllText(arquivoLog, linha + "\r\n", Encoding.UTF8);
            }
            catch { }
        }

        void Ui(MethodInvoker m) { if (IsDisposed) return; if (InvokeRequired) Invoke(m); else m(); }

        void SetOcupado(bool v, string msg)
        {
            Ui(delegate
            {
                ocupado = v;
                rodape.Text = msg;
                UseWaitCursor = v;
                if (v)
                {
                    barra.Style = ProgressBarStyle.Marquee; etapaTxt = msg; inicioProg = DateTime.Now;
                    painelProg.Visible = true; relogio.Start(); MostrarProgresso();
                }
                else { relogio.Stop(); painelProg.Visible = false; barra.Style = ProgressBarStyle.Continuous; barra.Value = 0; }
                AtualizarEstado();
            });
        }

        void AtualizarEstado()
        {
            bool livre = !ocupado;
            bool temAdb = File.Exists(motor.Adb);
            btnProcurar.Enabled = livre && temAdb && !conectado;
            cmbIp.Enabled = livre && !conectado;
            btnConectar.Enabled = livre && temAdb;
            btnConectar.Text = conectado ? "Desconectar" : "Conectar";
            btnVerificar.Enabled = livre && conectado;
            bool temLista = grade.Rows.Count > 0;
            btnPadrao.Enabled = btnManterTodos.Enabled = btnZerar.Enabled = livre && temLista;
            grade.Enabled = livre;
            btnExecutar.Enabled = livre && conectado && root && temLista;
            btnIr.Enabled = livre;
            btnTela.Enabled = livre && conectado;
            chkBackup.Enabled = chkAnim.Enabled = chkLauncher.Enabled = chkVigia.Enabled = chkSistema.Enabled = livre;

            if (conectado)
            {
                lblStatus.Text = root ? "● Conectado" : "● Conectado (sem root)";
                lblStatus.BackColor = root ? Cores.VerdeFundo : Cores.AmareloFundo;
                lblStatus.ForeColor = root ? Cores.VerdeTxt : Cores.AmareloTxt;
            }
            else
            {
                lblStatus.Text = "● Desconectado";
                lblStatus.BackColor = Cores.VermelhoFundo; lblStatus.ForeColor = Cores.VermelhoTxt;
            }
        }

        static string EscolherPastaDados()
        {
            string perto = Path.GetDirectoryName(Application.ExecutablePath);
            try
            {
                string teste = Path.Combine(perto, ".teste_escrita");
                File.WriteAllText(teste, "ok"); File.Delete(teste);
                return perto;
            }
            catch
            {
                string docs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "MXQ-Otimizador");
                Directory.CreateDirectory(docs);
                return docs;
            }
        }

        void AbrirPasta(string p)
        {
            try { Directory.CreateDirectory(p); Process.Start("explorer.exe", "\"" + p + "\""); }
            catch (Exception ex) { MessageBox.Show(this, "Não foi possível abrir a pasta: " + ex.Message); }
        }

        void EmSegundoPlano(ThreadStart acao)
        {
            Thread t = new Thread(delegate ()
            {
                try { acao(); }
                catch (Exception ex) { Log("ERRO inesperado: " + ex.Message); SetOcupado(false, "Erro: " + ex.Message); }
            });
            t.IsBackground = true; t.Start();
        }

        // ================= 1. procurar / conectar =================
        void Procurar()
        {
            string prefixo = PrefixoDaRede();
            if (prefixo == null) { MessageBox.Show(this, "Não encontrei uma rede ativa neste PC. Conecte o PC na rede e tente de novo."); return; }
            SetOcupado(true, "Procurando caixas na rede " + prefixo + ".x ...");
            Log("Procurando caixas com ADB aberto em " + prefixo + ".1 a .254 ...");
            EmSegundoPlano(delegate
            {
                List<string> achados = new List<string>();
                object trava = new object();
                List<Thread> ths = new List<Thread>();
                for (int i = 1; i <= 254; i++)
                {
                    string ip = prefixo + "." + i;
                    Thread th = new Thread(delegate ()
                    {
                        try
                        {
                            using (TcpClient c = new TcpClient())
                            {
                                IAsyncResult ar = c.BeginConnect(ip, 5555, null, null);
                                if (ar.AsyncWaitHandle.WaitOne(1200) && c.Connected) lock (trava) achados.Add(ip);
                            }
                        }
                        catch { }
                    });
                    th.IsBackground = true; th.Start(); ths.Add(th);
                }
                foreach (Thread th in ths) th.Join(2500);
                achados.Sort(delegate (string a, string b) { return UltimoOcteto(a).CompareTo(UltimoOcteto(b)); });
                Ui(delegate
                {
                    cmbIp.Items.Clear();
                    foreach (string a in achados) cmbIp.Items.Add(a);
                    if (achados.Count > 0)
                    {
                        cmbIp.SelectedIndex = 0;
                        lblInfo.Text = achados.Count == 1
                            ? "Caixa encontrada em " + achados[0] + ". Clique em Conectar."
                            : achados.Count + " aparelhos encontrados. Escolha o IP na lista e clique em Conectar.";
                        Log("Encontrado(s): " + string.Join(", ", achados.ToArray()));
                    }
                    else
                    {
                        lblInfo.Text = "Nenhuma caixa com a conexão aberta. Se a sua não apareceu, clique em Conectar com o IP dela para ver como liberar.";
                        Log("Nenhum aparelho com a porta 5555 aberta.");
                    }
                });
                SetOcupado(false, "Pronto.");
            });
        }

        static int UltimoOcteto(string ip) { int n; int.TryParse(ip.Substring(ip.LastIndexOf('.') + 1), out n); return n; }

        /// <summary>Usa o adaptador de rede que tem gateway (evita redes virtuais).</summary>
        static string PrefixoDaRede()
        {
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    IPInterfaceProperties p = ni.GetIPProperties();
                    bool temGw = false;
                    foreach (GatewayIPAddressInformation gw in p.GatewayAddresses)
                        if (gw.Address.AddressFamily == AddressFamily.InterNetwork && !gw.Address.ToString().StartsWith("0.")) temGw = true;
                    if (!temGw) continue;
                    foreach (UnicastIPAddressInformation u in p.UnicastAddresses)
                        if (u.Address.AddressFamily == AddressFamily.InterNetwork)
                        {
                            string[] b = u.Address.ToString().Split('.');
                            return b[0] + "." + b[1] + "." + b[2];
                        }
                }
            }
            catch { }
            return null;
        }

        void Conectar()
        {
            string device;
            if (!Regras.ValidarIp(cmbIp.Text, out device))
            {
                MessageBox.Show(this, "IP inválido. Use o formato 192.168.0.10 (opcionalmente :5555).", "MXQ Otimizador",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                cmbIp.Focus(); return;
            }
            SetOcupado(true, "Conectando em " + device + " ...");
            Log("Conectando em " + device + " ...");
            EmSegundoPlano(delegate
            {
                bool r; string modelo, erro;
                bool ok = motor.Conectar(device, out r, out modelo, out erro);
                Hw hw = ok ? motor.LerHardware() : null;
                SetOcupado(false, ok ? "Conectado." : "Não conectado.");
                Ui(delegate
                {
                    conectado = ok; root = ok && r;
                    if (ok)
                    {
                        try { File.WriteAllText(Path.Combine(PastaDados, "ultimo_ip.txt"), cmbIp.Text.Trim()); } catch { }
                        lblInfo.Text = root ? "Conectado em " + device + ". Clique em Verificar aparelho."
                                            : "Conectado, mas SEM root. Rode os comandos do terminal na caixa (com su) e reconecte.";
                        MostrarHardware(hw);
                        Log("Conectado: " + modelo + (root ? " (root)" : " (SEM root)"));
                        if (!root) MostrarTutorial("sem_root");
                    }
                    else
                    {
                        Log(erro == "nao_autorizado" ? "A caixa pediu autorização de depuração na tela da TV."
                          : erro == "sem_resposta" ? "A caixa aceitou a conexão mas não respondeu."
                          : "Porta 5555 fechada ou caixa fora da rede.");
                        lblInfo.Text = "Não foi possível conectar. Veja as instruções na janela que abriu.";
                        lblHw.Visible = false;
                        if (MostrarTutorial(erro) == DialogResult.Retry) Conectar();
                    }
                    AtualizarEstado();
                });
            });
        }

        void Desconectar()
        {
            motor.Desconectar();
            conectado = false; root = false;
            grade.Rows.Clear(); lblResumo.Text = ""; lblHw.Visible = false;
            lblInfo.Text = "Desconectado. Lembre de reiniciar a caixa ao terminar (fecha o acesso pela rede).";
            Log("Desconectado.");
            AtualizarEstado();
        }

        void MostrarHardware(Hw h)
        {
            if (h == null) { lblHw.Visible = false; return; }
            List<string> p = new List<string>();
            p.Add(h.Modelo + " (" + h.Plataforma + ")");
            p.Add("Android " + h.AndroidReal + (h.AndroidFalso ? " [diz " + h.AndroidInformado + ": falso]" : ""));
            p.Add("RAM livre " + Regras.Tam(h.RamLivreKb) + (h.RamFalsa ? " [total " + Regras.Tam(h.RamTotalKb) + ": falso]" : " de " + Regras.Tam(h.RamTotalKb)));
            p.Add("Disco livre " + Regras.Tam(h.DiscoLivreKb) + " de " + Regras.Tam(h.DiscoTotalKb));
            if (h.TempC > 0) p.Add(h.TempC + " °C" + (h.TempC >= 80 ? " (quente)" : ""));
            lblHw.Text = string.Join("   •   ", p.ToArray());
            lblHw.Visible = true;
            Log("Caixa: " + string.Join(" | ", p.ToArray()));
        }

        DialogResult MostrarTutorial(string motivo)
        {
            using (Tutorial f = new Tutorial(motivo)) return f.ShowDialog(this);
        }

        // ================= 2. varredura =================
        void Varrer()
        {
            SetOcupado(true, "Verificando aplicativos ...");
            Log("Verificando aplicativos ...");
            EmSegundoPlano(delegate
            {
                if (!motor.Ping()) { PerdeuConexao(); return; }
                List<AppInfo> apps = motor.Varrer();
                Hw hw = motor.LerHardware();
                Ui(delegate
                {
                    MostrarHardware(hw);
                    PreencherGrade(apps);
                    int mal = 0, sus = 0, desc = 0;
                    foreach (AppInfo a in apps) { if (a.Categoria == Cat.Malware) mal++; else if (a.Categoria == Cat.Suspeito) sus++; else if (a.Categoria == Cat.Desconhecido) desc++; }
                    Log("Encontrados " + apps.Count + " apps: " + mal + " malware, " + sus + " suspeito(s), " + desc + " app(s) comum(ns).");
                    if (apps.Count == 0) Log("Nenhum app de terceiros. A caixa já está limpa.");
                    OferecerTerminal(apps);
                });
                SetOcupado(false, "Verificação concluída.");
            });
        }

        readonly HashSet<string> terminalJaPerguntado = new HashSet<string>();

        /// <summary>Sem o Terminal na caixa, nao da para reabrir a conexao depois de reiniciar: oferece instalar pela rede.</summary>
        void OferecerTerminal(List<AppInfo> apps)
        {
            foreach (AppInfo a in apps) if (a.Pkg == "jackpal.androidterm") return;
            string dev = motor.Device ?? "";
            if (terminalJaPerguntado.Contains(dev)) return;
            terminalJaPerguntado.Add(dev);
            Log("O Terminal Emulator não está instalado nesta caixa.");
            if (!File.Exists(Tutorial.ApkTerminal())) return;
            if (MessageBox.Show(this, "O Terminal Emulator não está instalado nesta caixa.\r\n\r\n" +
                    "Sem ele, depois que a caixa reiniciar não dá para conectar este programa de novo (precisaria do pendrive).\r\n\r\n" +
                    "Instalar o Terminal agora, pela rede?", "Terminal", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            SetOcupado(true, "Instalando o Terminal Emulator ...");
            EmSegundoPlano(delegate
            {
                string m; bool ok = motor.InstalarApk(Tutorial.ApkTerminal(), "jackpal.androidterm", out m);
                Log("Terminal Emulator: " + m);
                SetOcupado(false, ok ? "Terminal instalado." : "Terminal não instalado.");
            });
        }

        void PreencherGrade(List<AppInfo> apps)
        {
            grade.Rows.Clear();
            foreach (AppInfo a in apps)
            {
                int i = grade.Rows.Add();
                DataGridViewRow r = grade.Rows[i];
                r.Tag = a;
                r.Cells[0].Value = !SaiPorPadrao(a);
                r.Cells[1].Value = a.Nome;
                r.Cells[2].Value = a.Pkg;
                r.Cells[3].Value = a.Sistema ? "Sistema" : "Usuário";
                r.Cells[4].Value = a.Desativado ? "Desativado" : "Ativo";
                r.Cells[5].Value = a.Categoria == Cat.Malware ? "Malware" : a.Categoria == Cat.Suspeito ? "Suspeito" : a.Categoria == Cat.Protegido ? "Nosso" : (a.TelaInicial ? "Tela inicial" : "App comum");
                Color fundo = a.Categoria == Cat.Malware ? Cores.VermelhoFundo : a.Categoria == Cat.Suspeito ? Cores.LaranjaFundo : a.Categoria == Cat.Protegido ? Cores.VerdeFundo : Cores.AmareloFundo;
                Color txt = a.Categoria == Cat.Malware ? Cores.VermelhoTxt : a.Categoria == Cat.Suspeito ? Cores.LaranjaTxt : a.Categoria == Cat.Protegido ? Cores.VerdeTxt : Cores.AmareloTxt;
                r.Cells[6].Value = a.Motivo;
                r.Cells[6].ToolTipText = a.Motivo;
                r.Cells[5].Style.BackColor = fundo; r.Cells[5].Style.ForeColor = txt;
                r.Cells[5].Style.SelectionBackColor = fundo; r.Cells[5].Style.SelectionForeColor = txt;
                r.Cells[5].Style.Font = new Font("Segoe UI Semibold", 9F);
                if (a.Categoria == Cat.Protegido) { r.Cells[0].ReadOnly = true; r.Cells[0].Style.ForeColor = Cores.Suave; }
            }
            grade.ClearSelection();
            AtualizarResumo();
            AtualizarEstado();
        }

        static bool SaiPorPadrao(AppInfo a) { return a.Categoria == Cat.Malware || a.Categoria == Cat.Suspeito; }

        /// <summary>0 = recomendada, 1 = manter todos, 2 = remover todos (zerar).</summary>
        void AplicarSelecao(int modo)
        {
            if (modo == 2 && MessageBox.Show(this,
                    "Marcar TODOS os apps da lista para remover?\r\n\r\n" +
                    "A caixa fica só com o Android e a nossa tela inicial (ligue a opção Launcher Leve).\r\n" +
                    "Isso inclui o UniTV e o Terminal: sem o Terminal, para usar este programa de novo depois de reiniciar a caixa " +
                    "será preciso reinstalá-lo (pendrive).\r\n\r\nVocê ainda poderá desmarcar algum antes de executar.",
                    "Zerar a caixa", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            foreach (DataGridViewRow r in grade.Rows)
            {
                AppInfo a = (AppInfo)r.Tag;
                if (a.Categoria == Cat.Protegido) { r.Cells[0].Value = true; continue; }
                r.Cells[0].Value = modo == 1 ? true : modo == 2 ? false : !SaiPorPadrao(a);
            }
            if (modo == 2 && !chkLauncher.Checked) chkLauncher.Checked = true;
            AtualizarResumo();
        }

        List<AppInfo> Selecionados()
        {
            List<AppInfo> l = new List<AppInfo>();
            foreach (DataGridViewRow r in grade.Rows)
            {
                AppInfo a = (AppInfo)r.Tag;
                if (a == null || a.Categoria == Cat.Protegido) continue;
                if (!Convert.ToBoolean(r.Cells[0].Value)) l.Add(a);
            }
            return l;
        }

        void AtualizarResumo()
        {
            if (grade.Rows.Count == 0) { lblResumo.Text = ""; return; }
            List<AppInfo> s = Selecionados();
            lblResumo.Text = grade.Rows.Count + " apps na lista  •  " + s.Count + " marcado(s) para remover";
            lblResumo.ForeColor = s.Count > 0 ? Cores.VermelhoTxt : Cores.Suave;
        }

        void PerdeuConexao()
        {
            Log("A conexão com a caixa caiu. Nada mais foi feito a partir deste ponto.");
            SetOcupado(false, "Conexão perdida.");
            Ui(delegate
            {
                conectado = false; root = false; AtualizarEstado();
                lblInfo.Text = "A conexão caiu (a caixa reiniciou ou saiu da rede). Rode os comandos no terminal da caixa e conecte de novo.";
                MessageBox.Show(this, "A conexão com a caixa caiu.\r\n\r\nSe ela reiniciou, rode de novo os comandos no Terminal Emulator e clique em Conectar.",
                    "MXQ Otimizador", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            });
        }

        // ================= ajuste da imagem na TV =================
        void AjustarTela()
        {
            if (!motor.Ping()) { Log("A caixa não respondeu. Conecte de novo."); conectado = false; root = false; AtualizarEstado(); return; }
            using (AjusteTela a = new AjusteTela(motor, Log)) a.ShowDialog(this);
        }

        // ================= 4. executar =================
        void Executar()
        {
            List<AppInfo> remover = Selecionados();
            // instaladores primeiro, depois apps de sistema, depois o resto
            remover.Sort(delegate (AppInfo x, AppInfo y) { return Prioridade(x).CompareTo(Prioridade(y)); });
            bool bk = chkBackup.Checked, an = chkAnim.Checked, si = chkSistema.Checked, la = chkLauncher.Checked, vi = chkVigia.Checked;

            if (remover.Count == 0 && !an && !si && !la && !vi)
            { MessageBox.Show(this, "Nada para fazer: nenhum app desmarcado e nenhuma opção ligada.", "MXQ Otimizador"); return; }

            // a tela inicial atual so pode sair se o Launcher Leve entrar no lugar (senao a caixa fica sem tela)
            List<AppInfo> telas = remover.FindAll(delegate (AppInfo a) { return a.TelaInicial; });
            if (telas.Count > 0 && !la)
            {
                MessageBox.Show(this, "Você marcou a tela inicial da caixa (" + telas[0].Nome + ") para remover, mas a opção " +
                    "\"Instalar Launcher Leve\" está desligada. A caixa ficaria sem tela inicial.\r\n\r\n" +
                    "Ligue a opção Launcher Leve ou mantenha " + telas[0].Nome + ".", "Tela inicial", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            remover.RemoveAll(delegate (AppInfo a) { return a.TelaInicial; });
            bool semTerminal = false;
            foreach (AppInfo a in remover) if (a.Pkg == "jackpal.androidterm") semTerminal = true;
            if (semTerminal) terminalJaPerguntado.Add(motor.Device ?? "");

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Confirme o que será feito na caixa:\r\n");
            if (bk) sb.AppendLine("•  Backup antes (APKs + dados)");
            if (remover.Count + telas.Count > 0)
            {
                sb.AppendLine("•  Remover/desativar " + (remover.Count + telas.Count) + " app(s):");
                int mostrados = 0;
                foreach (AppInfo a in remover)
                {
                    if (++mostrados > 25) { sb.AppendLine("       ... e mais " + (remover.Count - 25)); break; }
                    sb.AppendLine("       - " + a.Nome + "  (" + a.Pkg + ")" + (a.Categoria == Cat.Desconhecido ? "   <- escolhido por você" : ""));
                }
                foreach (AppInfo a in telas) sb.AppendLine("       - " + a.Nome + "  (tela inicial: sai depois que o Launcher Leve assumir)");
            }
            if (an) sb.AppendLine("•  Reduzir animações");
            if (si) sb.AppendLine("•  Desativar apps de sistema inúteis");
            if (la) sb.AppendLine("•  Instalar Launcher Leve");
            if (vi) sb.AppendLine("•  Instalar limpeza automática + boot");
            int desc = 0; foreach (AppInfo a in remover) if (a.Categoria == Cat.Desconhecido) desc++;
            if (desc > 0) sb.AppendLine("\r\nAtenção: " + desc + " app(s) não são malware conhecido. Confira se não usa nenhum deles.");
            if (!bk && remover.Count > 0) sb.AppendLine("\r\nAtenção: backup DESLIGADO. Apps removidos só voltam reinstalando.");
            if (semTerminal) sb.AppendLine("\r\nAtenção: o Terminal será removido. Para usar este programa de novo depois de reiniciar, será preciso reinstalá-lo.");
            sb.AppendLine("\r\nContinuar?");
            if (MessageBox.Show(this, sb.ToString(), "Confirmar limpeza", MessageBoxButtons.YesNo,
                desc > 0 || !bk ? MessageBoxIcon.Warning : MessageBoxIcon.Question) != DialogResult.Yes) return;

            bool fazerBackup = bk && remover.Count + telas.Count > 0;   // sem app para remover, nao ha o que guardar
            // pesos aproximados pelo tempo de cada coisa (backup de um app demora mais que remover)
            const int PB = 3, PESPERA = 4, PLAUNCHER = 3;
            int nRemoviveis = 0; foreach (AppInfo a in remover) if (!a.Sistema) nRemoviveis++;
            int total = (fazerBackup ? PB * (remover.Count + telas.Count + 1) : 0) + (an ? 1 : 0) + remover.Count + telas.Count +
                        (nRemoviveis > 0 ? PESPERA : 0) + (si ? 1 : 0) + (la ? PLAUNCHER : 0) + (vi ? 1 : 0) + 1;
            SetOcupado(true, "Executando limpeza ...");
            Ui(delegate { barra.Style = ProgressBarStyle.Continuous; barra.Maximum = Math.Max(1, total); barra.Value = 0; });
            Log("========== Início da limpeza ==========");

            EmSegundoPlano(delegate
            {
                int ok = 0, falhou = 0, voltaram = 0;
                if (!motor.Ping()) { PerdeuConexao(); return; }

                if (fazerBackup)
                {
                    string pasta = Path.Combine(Path.Combine(PastaDados, "backups"), "mxq_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
                    List<string> alvos = new List<string>();
                    foreach (AppInfo a in remover) alvos.Add(a.Pkg);
                    foreach (AppInfo a in telas) alvos.Add(a.Pkg);
                    if (!alvos.Contains("com.unitvnet.tvod") && motor.Existe("com.unitvnet.tvod")) alvos.Add("com.unitvnet.tvod");
                    Log("Backup de " + alvos.Count + " app(s) em: " + pasta);
                    int nb = 0, marcaInicio = 0;
                    Ui(delegate { marcaInicio = barra.Value; });
                    int f = motor.Backup(alvos, pasta, delegate (string p)
                    {
                        nb++;
                        if (nb > 1) Passo(PB);
                        Etapa("Backup " + nb + " de " + alvos.Count + ": " + Regras.NomeAmigavel(p));
                    });
                    Ui(delegate { barra.Value = Math.Min(barra.Maximum, marcaInicio + PB * (remover.Count + telas.Count + 1)); });
                    if (f > 0)
                    {
                        Log("Backup: " + f + " app(s) não foram copiados por completo.");
                        DialogResult d = DialogResult.No;
                        Ui(delegate
                        {
                            d = MessageBox.Show(this, f + " app(s) não tiveram backup completo.\r\n\r\nContinuar a limpeza mesmo assim?",
                                "Backup incompleto", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                        });
                        if (d != DialogResult.Yes) { Log("Limpeza cancelada por você após o backup."); SetOcupado(false, "Cancelado."); return; }
                    }
                    else Log("Backup concluído.");
                }

                if (an) { Etapa("Reduzindo animações"); Log(motor.ReduzirAnimacoes() ? "Animações reduzidas (0.5x)." : "Animações: não confirmou a mudança."); Passo(); }

                int nr = 0;
                foreach (AppInfo a in remover)
                {
                    nr++;
                    Etapa("Removendo " + nr + " de " + (remover.Count + telas.Count) + ": " + a.Nome);
                    if (!motor.Ping()) { PerdeuConexao(); return; }
                    string res;
                    bool r = motor.Remover(a, out res);
                    if (r) ok++; else falhou++;
                    Log((r ? "  OK   " : "  FALHA ") + a.Nome + " (" + a.Pkg + "): " + res);
                    Passo();
                }

                // confere se algum app removido voltou sozinho (instalador escondido)
                List<AppInfo> removidos = new List<AppInfo>();
                foreach (AppInfo a in remover) if (!a.Sistema) removidos.Add(a);
                if (removidos.Count > 0)
                {
                    Log("Aguardando 20 s para conferir se algum app volta sozinho ...");
                    for (int seg = 20; seg > 0; seg--)
                    {
                        Etapa("Conferindo se algum app volta sozinho: " + seg + " s");
                        Thread.Sleep(1000);
                        if (seg % 5 == 0) Passo();
                    }
                    foreach (AppInfo a in removidos)
                        if (motor.Existe(a.Pkg))
                        {
                            voltaram++;
                            string res; motor.Remover(a, out res);
                            Log("  VOLTOU " + a.Pkg + ": removido de novo (" + res + "). Pode haver outro instalador escondido.");
                        }
                }

                if (si) { Etapa("Desativando apps de sistema inúteis"); Log("Apps de sistema inúteis desativados: " + motor.DesativarSistemaInutil()); Passo(); }
                if (la)
                {
                    Etapa("Instalando o Launcher Leve");
                    string m; bool r = motor.InstalarLauncher(Path.Combine(Path.Combine(AppDir, "recursos"), "LauncherLeve.apk"), out m);
                    Log("Launcher Leve: " + m); Passo(PLAUNCHER);
                    foreach (AppInfo t in telas)
                    {
                        nr++;
                        Etapa("Removendo " + nr + " de " + (remover.Count + telas.Count) + ": " + t.Nome + " (tela inicial antiga)");
                        if (!r) { Log("  MANTIDO " + t.Nome + ": o Launcher Leve não assumiu, então a tela inicial antiga fica."); Passo(); continue; }
                        string res; bool rt = motor.Remover(t, out res);
                        if (rt) ok++; else falhou++;
                        Log((rt ? "  OK   " : "  FALHA ") + t.Nome + " (" + t.Pkg + "): " + res);
                        Passo();
                    }
                }
                if (vi)
                {
                    Etapa("Instalando a limpeza automática");
                    string m; motor.InstalarVigia(Path.Combine(Path.Combine(AppDir, "recursos"), "limpeza.sh"), out m);
                    Log("Limpeza automática: " + m); Passo();
                }

                Etapa("Conferindo o resultado");
                Hw depois = motor.LerHardware();
                Passo();
                Log("========== Fim: " + ok + " ok, " + falhou + " falha(s)" + (voltaram > 0 ? ", " + voltaram + " voltaram" : "") + ". RAM livre agora: " + Regras.Tam(depois.RamLivreKb) + " ==========");
                Ui(delegate { MostrarHardware(depois); });
                SetOcupado(false, "Limpeza concluída.");
                Ui(delegate
                {
                    MessageBox.Show(this,
                        "Limpeza concluída.\r\n\r\n" + ok + " app(s) removidos/desativados" + (falhou > 0 ? ", " + falhou + " falha(s)" : "") + ".\r\n" +
                        "RAM livre agora: " + Regras.Tam(depois.RamLivreKb) + ".\r\n\r\n" +
                        "Ao terminar, reinicie a caixa (tira da tomada ~10 s): isso fecha o acesso pela rede.",
                        "MXQ Otimizador", MessageBoxButtons.OK, falhou > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
                });
                Varrer();
            });
        }

        static int Prioridade(AppInfo a)
        {
            if (Regras.EhInstalador(a.Pkg)) return 0;
            if (a.Sistema) return 1;
            return 2;
        }

        void Passo() { Passo(1); }
        void Passo(int n) { Ui(delegate { barra.Value = Math.Min(barra.Maximum, barra.Value + n); MostrarProgresso(); }); }

        /// <summary>Mostra o que esta sendo feito agora (texto ao lado da barra e no rodape).</summary>
        void Etapa(string s) { Ui(delegate { etapaTxt = s; rodape.Text = s; MostrarProgresso(); }); }

        void MostrarProgresso()
        {
            if (!painelProg.Visible) return;
            TimeSpan dt = DateTime.Now - inicioProg;
            string tempo = ((int)dt.TotalMinutes) + ":" + dt.Seconds.ToString("00");
            string pct = barra.Style == ProgressBarStyle.Marquee ? "" : (barra.Value * 100 / Math.Max(1, barra.Maximum)) + "%   •   ";
            lblProg.Text = etapaTxt + "   •   " + pct + tempo;
        }

        /// <summary>Preenche a tela com dados de exemplo (usado so pela captura de tela).</summary>
        public void Demonstracao()
        {
            conectado = true; root = true;
            cmbIp.Text = "192.168.0.50";
            lblInfo.Text = "Conectado em 192.168.0.50:5555. Clique em Verificar aparelho.";
            Hw h = new Hw();
            h.Modelo = "TV BOX"; h.Plataforma = "dolphin"; h.AndroidInformado = "13.1"; h.Sdk = 24; h.AndroidReal = "7.0";
            h.RamTotalKb = 536870912; h.RamLivreKb = 266668; h.DiscoLivreKb = 3150020; h.DiscoTotalKb = 4298788; h.TempC = 76;
            h.RamFalsa = true; h.AndroidFalso = true;
            MostrarHardware(h);
            string[,] ex = {
                { "com.android.netservice", "s" }, { "com.lssa.service", "" }, { "com.android.syshub", "" },
                { "com.android.keychain2d", "" }, { "com.systemoptimizer.tool", "" }, { "com.longtv.mxqlauncher", "h" },
                { "com.world.youcinetv", "" }, { "com.ionitech.airscreen", "" }, { "com.unitvnet.tvod", "" }, { "jackpal.androidterm", "" } };
            List<AppInfo> apps = new List<AppInfo>();
            for (int i = 0; i < ex.GetLength(0); i++)
            {
                AppInfo a = new AppInfo(); a.Pkg = ex[i, 0]; a.Sistema = ex[i, 1] == "s"; a.TelaInicial = ex[i, 1] == "h";
                a.Categoria = Regras.Analisar(a.Pkg, a.Sistema, "", out a.Motivo); a.Nome = Regras.NomeAmigavel(a.Pkg);
                if (a.TelaInicial) a.Motivo = "TELA INICIAL desta caixa. Só sai junto com o Launcher Leve. " + a.Motivo;
                apps.Add(a);
            }
            PreencherGrade(apps);
            grade.Rows[7].Cells[0].Value = false;   // simula o usuario desmarcando um app comum
            painelProg.Visible = true; barra.Style = ProgressBarStyle.Continuous; barra.Maximum = 100; barra.Value = 42;
            etapaTxt = "Backup 12 de 31: flymarket"; inicioProg = DateTime.Now.AddSeconds(-83); MostrarProgresso();
            AtualizarResumo();
            Log("Encontrados 10 apps: 3 malware, 2 suspeito(s), 5 app(s) comum(ns).");
            Log("  OK   netservice (instalador oculto) (com.android.netservice): desativado (app de sistema)");
            AtualizarEstado();
        }

        void ExplicarIr()
        {
            if (!conectado)
            {
                MessageBox.Show(this, "Conecte a caixa primeiro. A correção é feita na caixa: escolha a marca da TV, " +
                    "aperte o volume no controle da TV e o programa descobre e corrige o conflito.",
                    "Controle da TV", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (!motor.Ping()) { Log("A caixa não respondeu. Conecte de novo."); conectado = false; root = false; AtualizarEstado(); return; }
            using (ControleTv c = new ControleTv(motor, root, Log)) c.ShowDialog(this);
        }
    }
}
