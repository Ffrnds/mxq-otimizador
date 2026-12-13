// Janela de ajuda: como liberar a conexao na caixa (Terminal + comandos).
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
    // ================= janela de tutorial =================
    public class Tutorial : Form
    {
        const string COMANDOS = "su\r\nsetprop service.adb.tcp.port 5555\r\nstop adbd\r\nstart adbd";

        public Tutorial(string motivo)
        {
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "Como liberar a conexão na caixa";
            Font = new Font("Segoe UI", 9.75F);
            BackColor = Color.White;
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(18);

            TableLayoutPanel t = new TableLayoutPanel();
            t.AutoSize = true; t.ColumnCount = 1; t.Dock = DockStyle.Fill;

            Label cab = new Label(); cab.AutoSize = true; cab.Font = new Font("Segoe UI Semibold", 12F);
            cab.MaximumSize = new Size(560, 0); cab.Margin = new Padding(0, 0, 0, 8);
            Label exp = new Label(); exp.AutoSize = true; exp.MaximumSize = new Size(560, 0); exp.ForeColor = Cores.Suave; exp.Margin = new Padding(0, 0, 0, 10);

            if (motivo == "nao_autorizado")
            {
                cab.Text = "Autorize a depuração na tela da TV";
                exp.Text = "A caixa mostrou (ou vai mostrar) uma pergunta \"Permitir depuração USB?\" na TV. Marque \"Sempre permitir\" e confirme com o controle. Depois clique em Tentar de novo.";
            }
            else if (motivo == "sem_root")
            {
                cab.Text = "Conectado, mas sem acesso root";
                exp.Text = "Para limpar a caixa, a conexão precisa ser aberta pelo terminal com root. Rode os comandos abaixo na caixa (o su deve mudar o final da linha de $ para #) e reconecte.";
            }
            else
            {
                cab.Text = "A caixa recusou a conexão";
                exp.Text = "A conexão pela rede (ADB) está desligada na caixa. Isso é normal e precisa ser feito a cada vez que ela reinicia.";
            }
            t.Controls.Add(cab); t.Controls.Add(exp);

            t.Controls.Add(Passo("1", "Na caixa, instale o app Terminal Emulator. O APK vem junto com este programa: copie para um pendrive, " +
                                      "ligue o pendrive na caixa e abra o arquivo pelo gerenciador de arquivos (se pedir, permita \"fontes desconhecidas\")."));
            FlowLayoutPanel bApk = new FlowLayoutPanel(); bApk.AutoSize = true; bApk.Margin = new Padding(30, 0, 0, 8);
            Button salvarApk = new Button(); salvarApk.Text = "Copiar APK do Terminal para o pendrive..."; salvarApk.AutoSize = true;
            salvarApk.Padding = new Padding(10, 3, 10, 3); salvarApk.FlatStyle = FlatStyle.Flat;
            salvarApk.Click += delegate { CopiarApkTerminal(this); };
            Button verApk = new Button(); verApk.Text = "Abrir pasta do APK"; verApk.AutoSize = true;
            verApk.Padding = new Padding(10, 3, 10, 3); verApk.FlatStyle = FlatStyle.Flat; verApk.Margin = new Padding(8, 3, 0, 3);
            verApk.Click += delegate
            {
                string apk = ApkTerminal();
                if (File.Exists(apk)) Process.Start("explorer.exe", "/select,\"" + apk + "\"");
                else MessageBox.Show(this, "TerminalEmulator.apk não está na pasta recursos.", "Terminal");
            };
            bApk.Controls.Add(salvarApk); bApk.Controls.Add(verApk);
            t.Controls.Add(bApk);
            t.Controls.Add(Passo("2", "Abra o Terminal e digite os comandos abaixo, um por linha, apertando Enter após cada um:"));

            // Label (e nao caixa de texto): nao fica tudo selecionado e cresce com a escala da tela
            Label cmd = new Label(); cmd.Text = COMANDOS; cmd.AutoSize = true;
            cmd.Font = new Font("Consolas", 11F); cmd.BackColor = Color.FromArgb(17, 24, 39); cmd.ForeColor = Color.FromArgb(134, 239, 172);
            cmd.Padding = new Padding(12, 8, 40, 8); cmd.Margin = new Padding(30, 4, 0, 10); cmd.MinimumSize = new Size(500, 0);
            t.Controls.Add(cmd);

            t.Controls.Add(Passo("3", "Se aparecer uma janela do SuperSU pedindo permissão, aceite. Depois do su, o final da linha deve virar #."));
            t.Controls.Add(Passo("4", "Volte aqui e clique em Tentar de novo."));

            Label obs = new Label(); obs.AutoSize = true; obs.MaximumSize = new Size(560, 0); obs.ForeColor = Cores.AmareloTxt;
            obs.Margin = new Padding(0, 8, 0, 6);
            obs.Text = "Se o su der \"not found\" ou \"permission denied\", a caixa não tem root e este programa não consegue limpá-la.";
            t.Controls.Add(obs);

            FlowLayoutPanel bts = new FlowLayoutPanel(); bts.AutoSize = true; bts.FlowDirection = FlowDirection.RightToLeft; bts.Dock = DockStyle.Fill;
            bts.Margin = new Padding(0, 8, 0, 0);
            Button tentar = new Button(); tentar.Text = "Tentar de novo"; tentar.AutoSize = true; tentar.Padding = new Padding(10, 3, 10, 3);
            tentar.DialogResult = DialogResult.Retry; tentar.BackColor = Cores.Azul; tentar.ForeColor = Color.White; tentar.FlatStyle = FlatStyle.Flat;
            Button fechar = new Button(); fechar.Text = "Fechar"; fechar.AutoSize = true; fechar.Padding = new Padding(10, 3, 10, 3);
            fechar.DialogResult = DialogResult.Cancel; fechar.FlatStyle = FlatStyle.Flat;
            Button copiar = new Button(); copiar.Text = "Copiar comandos"; copiar.AutoSize = true; copiar.Padding = new Padding(10, 3, 10, 3); copiar.FlatStyle = FlatStyle.Flat;
            copiar.Click += delegate { try { Clipboard.SetText(COMANDOS); copiar.Text = "Copiado!"; } catch { } };
            bts.Controls.Add(tentar); bts.Controls.Add(fechar); bts.Controls.Add(copiar);
            t.Controls.Add(bts);

            Controls.Add(t);
            AcceptButton = tentar; CancelButton = fechar;
        }

        public static string ApkTerminal()
        {
            return Path.Combine(Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "recursos"), "TerminalEmulator.apk");
        }

        /// <summary>Copia o APK do Terminal para a pasta escolhida (normalmente o pendrive).</summary>
        public static void CopiarApkTerminal(IWin32Window dono)
        {
            string apk = ApkTerminal();
            if (!File.Exists(apk)) { MessageBox.Show(dono, "TerminalEmulator.apk não está na pasta recursos do programa.", "Terminal"); return; }
            using (FolderBrowserDialog d = new FolderBrowserDialog())
            {
                d.Description = "Escolha o pendrive (ou a pasta) para onde copiar o APK do Terminal Emulator";
                foreach (DriveInfo di in DriveInfo.GetDrives())
                    if (di.DriveType == DriveType.Removable && di.IsReady) { d.SelectedPath = di.RootDirectory.FullName; break; }
                if (d.ShowDialog(dono) != DialogResult.OK) return;
                try
                {
                    string destino = Path.Combine(d.SelectedPath, "TerminalEmulator.apk");
                    File.Copy(apk, destino, true);
                    MessageBox.Show(dono, "Copiado para:\r\n" + destino + "\r\n\r\nNa caixa: ligue o pendrive, abra o gerenciador de arquivos, " +
                        "entre no pendrive e abra TerminalEmulator.apk para instalar.", "Terminal", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex) { MessageBox.Show(dono, "Não consegui copiar: " + ex.Message, "Terminal", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            }
        }

        static Control Passo(string n, string texto)
        {
            TableLayoutPanel p = new TableLayoutPanel(); p.AutoSize = true; p.ColumnCount = 2; p.Margin = new Padding(0, 2, 0, 4);
            Label num = new Label(); num.Text = n; num.AutoSize = true; num.Padding = new Padding(6, 1, 6, 1);
            num.BackColor = Cores.Azul; num.ForeColor = Color.White; num.Font = new Font("Segoe UI Semibold", 9F); num.Margin = new Padding(0, 1, 8, 0);
            Label l = new Label(); l.Text = texto; l.AutoSize = true; l.MaximumSize = new Size(530, 0); l.Margin = new Padding(0, 2, 0, 0);
            p.Controls.Add(num, 0, 0); p.Controls.Add(l, 1, 0);
            return p;
        }
    }
}
