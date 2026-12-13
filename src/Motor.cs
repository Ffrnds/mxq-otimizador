// Motor: conversa com a caixa pelo adb.exe que fica ao lado do programa.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;

namespace MxqOtimizador
{
    // ------------------------------------------------------------------
    // Motor: fala com a caixa pelo adb.exe que fica ao lado do programa.
    // ------------------------------------------------------------------
    public class Motor
    {
        public readonly string Adb;
        public string Device;
        /// <summary>true = o adb entra como usuario comum e cada comando passa pelo su.</summary>
        public bool UsarSu;
        public Action<string> Log = delegate { };

        public Motor(string adb) { Adb = adb; }

        public string Run(string args, int timeoutMs)
        {
            if (!File.Exists(Adb)) return "ERRO: adb.exe nao encontrado";
            StringBuilder sb = new StringBuilder();
            object trava = new object();
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(Adb, args);
                psi.UseShellExecute = false; psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = Encoding.UTF8; psi.StandardErrorEncoding = Encoding.UTF8;
                using (Process p = new Process())
                {
                    p.StartInfo = psi;
                    p.OutputDataReceived += (s, e) => { if (e.Data != null) lock (trava) sb.AppendLine(e.Data); };
                    p.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (trava) sb.AppendLine(e.Data); };
                    p.Start();
                    p.BeginOutputReadLine(); p.BeginErrorReadLine();
                    if (!p.WaitForExit(timeoutMs))
                    {
                        try { p.Kill(); } catch { }
                        return "ERRO: tempo esgotado";
                    }
                    p.WaitForExit();
                }
            }
            catch (Exception ex) { return "ERRO: " + ex.Message; }
            lock (trava) return sb.ToString().Trim();
        }

        public string Shell(string cmd) { return Shell(cmd, 60000); }
        public string Shell(string cmd, int timeoutMs)
        {
            if (cmd.IndexOf('"') >= 0) throw new ArgumentException("comando com aspas duplas nao suportado");
            if (UsarSu) cmd = Regras.ComSu(cmd);
            return Run("-s " + Device + " shell \"" + cmd + "\"", timeoutMs);
        }

        public void IniciarServidor() { Run("start-server", 20000); }

        /// <summary>erro: "porta", "nao_autorizado", "sem_resposta" ou "".</summary>
        public bool Conectar(string device, out bool root, out string modelo, out string erro)
        {
            root = false; modelo = ""; erro = ""; UsarSu = false;
            Run("disconnect " + device, 5000);
            string r = Run("connect " + device, 15000);
            string rl = r.ToLowerInvariant();
            if (rl.Contains("cannot connect") || rl.Contains("failed") || rl.Contains("refused") || rl.Contains("unable") || rl.StartsWith("erro"))
            { erro = "porta"; return false; }
            string devs = Run("devices", 8000);
            if (devs.Contains(device + "\tunauthorized") || devs.Contains(device + " unauthorized"))
            { erro = "nao_autorizado"; return false; }
            if (devs.Contains(device + "\toffline"))
            {
                Run("disconnect " + device, 5000); Thread.Sleep(800);
                Run("connect " + device, 15000);
            }
            Device = device;
            string id = Shell("id", 10000);
            if (!id.Contains("uid=")) { erro = "sem_resposta"; return false; }
            root = id.Contains("uid=0(");
            if (!root)
            {
                // muitas caixas (ex.: Android 10) abrem o adb como "shell", mas tem su liberado
                UsarSu = true;
                if (Shell("id", 15000).Contains("uid=0(")) root = true;
                else UsarSu = false;
            }
            modelo = Shell("getprop ro.product.model", 10000).Trim();
            return true;
        }

        // ---------- controle da TV (infravermelho e HDMI-CEC) ----------
        static readonly string[] PASTAS_KL = { "/system/usr/keylayout", "/vendor/usr/keylayout", "/odm/usr/keylayout" };

        public string AcharDispositivoIr()
        {
            return Regras.ParseDispositivoIr(Shell("getevent -pl 2>/dev/null", 15000));
        }

        /// <summary>Grava os codigos do receptor por ate "segundos" e devolve os enderecos de controle vistos.</summary>
        public List<string> CapturarIr(string dispositivo, int segundos)
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(dispositivo ?? "", "^/dev/input/event[0-9]+$")) return new List<string>();
            string r = Shell("timeout " + segundos + " getevent -l -c 4 " + dispositivo, (segundos + 15) * 1000);
            return Regras.ParseEnderecosIr(r);
        }

        /// <summary>Caminho do mapa ativo para esse endereco, ou "".</summary>
        public string AcharMapaIr(string endereco)
        {
            if (!Regras.EnderecoIrValido(endereco)) return "";
            foreach (string d in PASTAS_KL)
            {
                string f = d + "/customer_ir_" + endereco + ".kl";
                if (Shell("[ -f " + f + " ] && echo TEM", 10000).Contains("TEM")) return f;
            }
            return "";
        }

        static bool CaminhoKlSeguro(string f)
        {
            return System.Text.RegularExpressions.Regex.IsMatch(f ?? "", "^/(system|vendor|odm)/usr/keylayout/customer_ir_[0-9a-f]{4}\\.kl$");
        }

        void Remontar(bool rw)
        {
            string m = rw ? "rw" : "ro";
            Shell("/sbin/busybox mount -o remount," + m + " /system 2>/dev/null; mount -o remount," + m + " /system 2>/dev/null; " +
                  "mount -o remount," + m + " / 2>/dev/null; mount -o remount," + m + " /vendor 2>/dev/null; sync", 20000);
        }

        /// <summary>Renomeia o mapa para .bak (reversivel). Nunca apaga.</summary>
        public bool DesativarMapaIr(string f, out string msg)
        {
            msg = "";
            if (!CaminhoKlSeguro(f)) { msg = "caminho inválido"; return false; }
            Remontar(true);
            Shell("mv " + f + " " + f + ".bak", 15000);
            bool ok = Shell("[ -f " + f + ".bak ] && [ ! -f " + f + " ] && echo FEITO", 10000).Contains("FEITO");
            Remontar(false);
            if (!ok) msg = "o sistema desta caixa é somente leitura (protegido) e não aceitou a mudança.";
            return ok;
        }

        public bool RestaurarMapaIr(string f)
        {
            if (!CaminhoKlSeguro(f)) return false;
            Remontar(true);
            Shell("[ -f " + f + ".bak ] && mv " + f + ".bak " + f, 15000);
            bool ok = Shell("[ -f " + f + " ] && echo TEM", 10000).Contains("TEM");
            Remontar(false);
            return ok;
        }

        /// <summary>Volta todos os mapas que este programa desativou. Devolve quantos voltaram.</summary>
        public int RestaurarTodosMapasIr()
        {
            Remontar(true);
            int n = 0;
            foreach (string d in PASTAS_KL)
            {
                string r = Shell("for f in " + d + "/customer_ir_*.kl.bak; do [ -f $f ] && mv $f ${f%.bak} && echo VOLTOU; done 2>/dev/null", 20000);
                foreach (string l in r.Split('\n')) if (l.Trim() == "VOLTOU") n++;
            }
            Remontar(false);
            return n;
        }

        /// <summary>Recarrega os mapas do controle. false = precisa reiniciar a caixa.</summary>
        public bool ReiniciarIr()
        {
            if (Shell("getprop init.svc.multi_ir", 10000).Trim().Length == 0) return false;
            Shell("stop multi_ir; sleep 1; start multi_ir", 20000);
            return Shell("getprop init.svc.multi_ir", 10000).Contains("running");
        }

        /// <summary>Liga/desliga o HDMI-CEC do lado da caixa (configuracao do Android, reversivel).</summary>
        public void DefinirCec(bool ligado)
        {
            Shell("settings put global hdmi_control_enabled " + (ligado ? "1" : "0"), 10000);
        }

        // ---------- ajuste da imagem na TV (overscan) ----------
        /// <summary>Le o tamanho da tela e as margens atuais (em %). false = nao conseguiu ler o tamanho.</summary>
        public bool LerTela(out int w, out int h, out int sdk, out int pctLados, out int pctVert)
        {
            pctLados = 0; pctVert = 0; sdk = 0;
            int.TryParse(Shell("getprop ro.build.version.sdk", 10000).Trim(), out sdk);
            if (!Regras.ParseWmSize(Shell("wm size", 10000), out w, out h)) return false;
            Regras.ParseOverscanXml(Shell("cat /data/system/display_settings.xml 2>/dev/null", 10000), w, h, out pctLados, out pctVert);
            return true;
        }

        /// <summary>Aplica as margens. Devolve "" se deu certo, ou a mensagem de erro.</summary>
        public string AplicarMargens(int w, int h, int pctLados, int pctVert)
        {
            string r = (pctLados == 0 && pctVert == 0)
                ? Shell("wm overscan reset", 15000)
                : Shell("wm overscan " + Regras.MargensArg(w, h, pctLados, pctVert), 15000);
            string rl = r.ToLowerInvariant();
            if (rl.Contains("error") || rl.Contains("unknown") || rl.Contains("exception") || rl.Contains("usage") || rl.StartsWith("erro"))
                return r.Trim();
            return "";
        }

        public void Desconectar()
        {
            if (!string.IsNullOrEmpty(Device)) Run("disconnect " + Device, 5000);
        }

        public bool Ping()
        {
            if (string.IsNullOrEmpty(Device)) return false;
            return Shell("echo PING_OK", 8000).Contains("PING_OK");
        }

        public Hw LerHardware()
        {
            Hw h = new Hw();
            h.Modelo = Shell("getprop ro.product.model").Trim();
            h.Plataforma = Shell("getprop ro.board.platform").Trim();
            h.AndroidInformado = Shell("getprop ro.build.version.release").Trim();
            int.TryParse(Shell("getprop ro.build.version.sdk").Trim(), out h.Sdk);
            h.AndroidReal = Regras.AndroidDoSdk(h.Sdk);
            Regras.ParseMeminfo(Shell("cat /proc/meminfo"), out h.RamTotalKb, out h.RamLivreKb);
            Regras.ParseDf(Shell("df /data"), out h.DiscoLivreKb, out h.DiscoTotalKb);
            h.TempC = Regras.NormalizarTemp(Shell("cat /sys/class/thermal/thermal_zone0/temp 2>/dev/null"));
            h.RamFalsa = Regras.RamEhFalsa(h.RamTotalKb);
            h.AndroidFalso = Regras.AndroidEhFalso(h.AndroidInformado, h.Sdk);
            return h;
        }

        /// <summary>Lista apps de terceiros + malware disfarcado de app de sistema.</summary>
        public List<AppInfo> Varrer()
        {
            List<AppInfo> apps = Regras.ParsePacotes(Shell("pm list packages -3 -i"));
            HashSet<string> todos = Regras.ParseLista(Shell("pm list packages"));
            HashSet<string> sys = Regras.ParseLista(Shell("pm list packages -s"));
            HashSet<string> desat = Regras.ParseLista(Shell("pm list packages -d"));

            HashSet<string> ja = new HashSet<string>();
            foreach (AppInfo a in apps) ja.Add(a.Pkg);
            foreach (string m in Regras.MALWARE)
                if (todos.Contains(m) && !ja.Contains(m))
                {
                    AppInfo a = new AppInfo(); a.Pkg = m; a.Installer = "(sistema)"; apps.Add(a); ja.Add(m);
                }

            HashSet<string> telas = Regras.ParseLaunchers(Shell("cmd package query-activities -a android.intent.action.MAIN -c android.intent.category.HOME 2>/dev/null"));
            string home = Regras.ParseHome(Shell("cmd package resolve-activity -a android.intent.action.MAIN -c android.intent.category.HOME 2>/dev/null"));
            if (home.Length > 0 && home != "android") telas.Add(home);

            foreach (AppInfo a in apps)
            {
                a.Sistema = sys.Contains(a.Pkg);
                a.Desativado = desat.Contains(a.Pkg);
                a.TelaInicial = telas.Contains(a.Pkg);
                a.Categoria = Regras.Analisar(a.Pkg, a.Sistema, a.Installer, out a.Motivo);
                if (a.TelaInicial && a.Categoria != Cat.Protegido)
                    a.Motivo = "TELA INICIAL desta caixa. Só sai junto com o Launcher Leve. " + a.Motivo;
                a.Nome = Regras.NomeAmigavel(a.Pkg);
            }
            apps.Sort(delegate (AppInfo x, AppInfo y)
            {
                int c = Ordem(x.Categoria).CompareTo(Ordem(y.Categoria));
                return c != 0 ? c : string.Compare(x.Nome, y.Nome, StringComparison.OrdinalIgnoreCase);
            });
            return apps;
        }
        static int Ordem(Cat c) { return c == Cat.Malware ? 0 : c == Cat.Suspeito ? 1 : c == Cat.Desconhecido ? 2 : 3; }

        public bool Existe(string pkg)
        {
            return Regras.ParseLista(Shell("pm list packages " + pkg)).Contains(pkg);
        }

        /// <summary>Remove app de usuario; desativa app de sistema. Devolve texto do resultado.</summary>
        public bool Remover(AppInfo a, out string resultado)
        {
            resultado = "";
            if (!Regras.PodeMexer(a.Pkg)) { resultado = "BLOQUEADO pela trava de seguranca"; return false; }
            Shell("am force-stop " + a.Pkg);
            if (a.Sistema)
            {
                string r = Shell("pm disable " + a.Pkg);
                bool ok = r.Contains("disabled");
                resultado = ok ? "desativado (app de sistema)" : "falhou: " + Uma(r);
                return ok;
            }
            string u = Shell("pm uninstall " + a.Pkg);
            if (u.Contains("Success") && !Existe(a.Pkg)) { resultado = "removido"; return true; }
            // nao saiu (ou ficou uma copia de sistema): desativa
            if (Existe(a.Pkg))
            {
                string d = Shell("pm disable " + a.Pkg);
                if (d.Contains("disabled")) { resultado = "desativado (havia copia de sistema)"; return true; }
                resultado = "falhou: " + Uma(u) + " / " + Uma(d);
                return false;
            }
            resultado = "removido";
            return true;
        }

        public int DesativarSistemaInutil()
        {
            HashSet<string> todos = Regras.ParseLista(Shell("pm list packages"));
            HashSet<string> desat = Regras.ParseLista(Shell("pm list packages -d"));
            int n = 0;
            foreach (string p in Regras.SISTEMA_INUTIL)
            {
                if (!todos.Contains(p) || desat.Contains(p) || !Regras.PodeMexer(p)) continue;
                Shell("am force-stop " + p);
                if (Shell("pm disable " + p).Contains("disabled")) n++;
            }
            return n;
        }

        public bool ReduzirAnimacoes()
        {
            Shell("settings put global window_animation_scale 0.5; settings put global transition_animation_scale 0.5; settings put global animator_duration_scale 0.5");
            string g = Shell("settings get global window_animation_scale");
            return g.Contains("0.5");
        }

        /// <summary>Copia APK e dados de cada pacote para a pasta. Devolve quantos falharam.</summary>
        public int Backup(List<string> pacotes, string pasta, Action<string> progresso)
        {
            Directory.CreateDirectory(Path.Combine(pasta, "apks"));
            Directory.CreateDirectory(Path.Combine(pasta, "dados"));
            Shell("rm -rf /data/local/tmp/mxqbk; mkdir -p /data/local/tmp/mxqbk");
            int falhas = 0;
            foreach (string pkg in pacotes)
            {
                if (!Regras.PodeMexer(pkg) && pkg != "com.unitvnet.tvod") continue;
                progresso(pkg);
                bool okApk = false;
                string caminho = Shell("pm path " + pkg);
                int ix = caminho.IndexOf("package:");
                if (ix >= 0)
                {
                    string remoto = caminho.Substring(ix + 8).Replace("\r", "").Split('\n')[0].Trim();
                    string local = Path.Combine(Path.Combine(pasta, "apks"), pkg + ".apk");
                    Run("-s " + Device + " pull " + remoto + " \"" + local + "\"", 300000);
                    okApk = File.Exists(local) && new FileInfo(local).Length > 0;
                }
                string tgz = "/data/local/tmp/mxqbk/" + pkg + ".tar.gz";
                Shell("tar -czf " + tgz + " -C /data/data " + pkg + " 2>/dev/null; chmod 755 /data/local/tmp/mxqbk; chmod 644 " + tgz, 300000);
                string localTgz = Path.Combine(Path.Combine(pasta, "dados"), pkg + ".tar.gz");
                Run("-s " + Device + " pull " + tgz + " \"" + localTgz + "\"", 300000);
                bool okDados = File.Exists(localTgz) && new FileInfo(localTgz).Length > 0;
                if (!okApk || !okDados) falhas++;
            }
            Shell("rm -rf /data/local/tmp/mxqbk");
            return falhas;
        }

        /// <summary>Instala um APK do PC na caixa e confere se o pacote apareceu.</summary>
        public bool InstalarApk(string apk, string pacote, out string msg)
        {
            msg = "";
            if (!File.Exists(apk)) { msg = Path.GetFileName(apk) + " não encontrado na pasta recursos."; return false; }
            string r = Run("-s " + Device + " install -r \"" + apk + "\"", 180000);
            bool ok = Existe(pacote);
            msg = ok ? "instalado." : "falhou: " + Uma(r);
            return ok;
        }

        /// <summary>Instala o launcher e o torna padrao, sem nunca deixar a caixa sem tela inicial.</summary>
        public bool InstalarLauncher(string apk, out string msg)
        {
            msg = "";
            if (!File.Exists(apk)) { msg = "LauncherLeve.apk nao encontrado na pasta recursos."; return false; }
            string r = Run("-s " + Device + " install -r \"" + apk + "\"", 180000);
            if (!r.Contains("Success")) { msg = "instalacao falhou (" + Uma(r) + "). Nada foi desativado."; return false; }
            Shell("cmd package set-home-activity com.mxq.leve/.Home");
            string home = Regras.ParseHome(Shell("cmd package resolve-activity -a android.intent.action.MAIN -c android.intent.category.HOME"));
            if (home == "com.mxq.leve") { msg = "instalado e ja e a tela inicial."; }
            else if (home == "" || home == "android")
                msg = "instalado. Ha mais de uma tela inicial: na TV aperte Home e escolha Launcher Leve > Sempre.";
            else if (!Regras.PodeMexer(home))
                msg = "instalado. A tela inicial atual (" + home + ") e protegida e nao foi desativada.";
            else
            {
                Shell("pm disable " + home);
                string novo = Regras.ParseHome(Shell("cmd package resolve-activity -a android.intent.action.MAIN -c android.intent.category.HOME"));
                if (novo == "com.mxq.leve") msg = "instalado; launcher antigo (" + home + ") desativado.";
                else
                {
                    // algo deu errado: reativa o antigo para a caixa nao ficar sem tela inicial
                    Shell("pm enable " + home);
                    msg = "instalado, mas nao virou padrao; launcher antigo mantido. Na TV: Home > Launcher Leve > Sempre.";
                }
            }
            Shell("input keyevent KEYCODE_HOME");
            return true;
        }

        public bool InstalarVigia(string script, out string msg)
        {
            msg = "";
            if (!File.Exists(script)) { msg = "limpeza.sh nao encontrado na pasta recursos."; return false; }
            if (!Shell("[ -x /sbin/busybox ] && echo BB_OK").Contains("BB_OK"))
            { msg = "esta caixa nao tem /sbin/busybox; a limpeza automatica nao e compativel."; return false; }
            Shell("mkdir -p /data/local/limpeza");
            Run("-s " + Device + " push \"" + script + "\" /data/local/tmp/limpeza.sh", 60000);
            Shell("cp /data/local/tmp/limpeza.sh /data/local/limpeza/limpeza.sh; rm -f /data/local/tmp/limpeza.sh");
            Shell("chmod 755 /data/local/limpeza/limpeza.sh");
            if (!Shell("/sbin/busybox sh -n /data/local/limpeza/limpeza.sh && echo SINTAXE_OK").Contains("SINTAXE_OK"))
            { msg = "o script nao passou na checagem de sintaxe na caixa; nao foi iniciado."; return false; }
            Shell("[ -f /data/local/limpeza/limpeza.pid ] && kill $(cat /data/local/limpeza/limpeza.pid) 2>/dev/null; rm -f /data/local/limpeza/limpeza.pid");
            Shell("/sbin/busybox setsid /sbin/busybox sh /data/local/limpeza/limpeza.sh </dev/null >/dev/null 2>&1 &", 15000);
            Thread.Sleep(1500);
            bool ativo = Shell("/sbin/busybox sh /data/local/limpeza/limpeza.sh status").Contains("ATIVO");
            msg = ativo ? "vigia em execucao" : "vigia instalado, mas nao confirmou execucao";

            // inicio automatico no boot
            if (!Shell("[ -f /system/bin/preinstall.sh ] && echo TEM").Contains("TEM"))
            { msg += "; boot: esta caixa nao tem preinstall.sh (roda ate reiniciar)."; return ativo; }
            if (Shell("grep -q limpeza.sh /system/bin/preinstall.sh && echo JA").Contains("JA"))
            { msg += "; boot: ja configurado."; return ativo; }
            Shell("/sbin/busybox mount -o remount,rw /system");
            bool rw = Shell("mount | grep ' /system '").Contains("(rw");
            if (rw)
            {
                Shell("printf '\\n# Vigia de memoria/armazenamento (limpeza automatica)\\n[ -f /data/local/limpeza/limpeza.sh ] && /sbin/busybox setsid /sbin/busybox sh /data/local/limpeza/limpeza.sh </dev/null >/dev/null 2>&1 &\\n' >> /system/bin/preinstall.sh");
            }
            Shell("sync; /sbin/busybox mount -o remount,ro /system");
            bool okBoot = Shell("grep -q limpeza.sh /system/bin/preinstall.sh && echo JA").Contains("JA");
            bool ro = Shell("mount | grep ' /system '").Contains("(ro");
            msg += okBoot ? "; boot: configurado." : "; boot: nao foi possivel gravar (sistema protegido).";
            if (!ro) msg += " ATENCAO: /system ficou gravavel; reinicie a caixa.";
            return ativo;
        }

        static string Uma(string s)
        {
            if (s == null) return "";
            s = s.Replace("\r", " ").Replace("\n", " ").Trim();
            return s.Length > 120 ? s.Substring(0, 120) + "..." : s;
        }
    }
}
