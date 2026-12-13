// Regras de classificacao, listas e leitura das respostas da caixa (funcoes puras, testadas pelo autoteste).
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
    public enum Cat { Malware, Suspeito, Desconhecido, Protegido }

    public class AppInfo
    {
        public string Pkg = "";
        public string Nome = "";
        public string Installer = "";
        public bool Sistema;
        public bool Desativado;
        public bool TelaInicial;      // e uma tela inicial (launcher) instalada
        public string Motivo = "";    // explicacao mostrada ao usuario
        public Cat Categoria;
    }

    public class Hw
    {
        public string Modelo = "?", Plataforma = "?", AndroidInformado = "?", AndroidReal = "?";
        public int Sdk;
        public long RamTotalKb, RamLivreKb, DiscoLivreKb, DiscoTotalKb;
        public int TempC;
        public bool RamFalsa, AndroidFalso;
    }

    // ------------------------------------------------------------------
    // Regras e "parsers": funcoes puras, testadas pelo autoteste.
    // ------------------------------------------------------------------
    public static class Regras
    {
        // Listas carregadas de regras.txt (ao lado do .exe) ou da copia embutida no programa.
        public static string[] MALWARE = new string[0];
        // Instaladores: precisam ser neutralizados ANTES dos outros, senao reinstalam tudo.
        public static string[] INSTALADORES = new string[0];
        // Apps de sistema que podem ser desligados sem afetar o uso de TV (opcional).
        public static string[] SISTEMA_INUTIL = new string[0];
        public static Dictionary<string, string> NOMES = new Dictionary<string, string>();

        // ----- travas fixas no codigo: o arquivo de regras NAO consegue mudar isto -----
        // Apps do usuario que nunca saem da lista "manter".
        public static readonly string[] PROTEGIDOS = { "com.mxq.leve" };
        // Pacotes que o programa NUNCA desativa nem remove, aconteca o que acontecer.
        public static readonly string[] NUNCA_MEXER = {
            "android", "com.android.systemui", "com.android.settings", "com.android.phone",
            "com.android.providers.settings", "com.android.providers.media", "com.android.providers.downloads",
            "com.android.packageinstaller", "com.android.shell", "com.android.inputmethod.latin",
            "com.android.externalstorage", "com.android.defcontainer", "com.android.keychain",
            "com.google.android.gms", "com.google.android.gsf", "com.android.vending",
            "eu.chainfire.supersu", "com.mxq.leve"
        };

        // ================= arquivo de regras =================
        /// <summary>De onde as regras vieram (caminho do arquivo ou "embutidas").</summary>
        public static string FonteRegras = "";
        /// <summary>Linhas do arquivo de regras que foram ignoradas, com o motivo.</summary>
        public static List<string> AvisosRegras = new List<string>();

        static Regras() { CarregarPadrao(); }

        /// <summary>Usa regras.txt ao lado do .exe; se nao houver, a copia embutida no programa.</summary>
        public static void CarregarPadrao()
        {
            string externo = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "regras.txt");
            if (File.Exists(externo))
            {
                try { Carregar(File.ReadAllText(externo, Encoding.UTF8)); FonteRegras = externo; return; }
                catch (Exception ex) { AvisosRegras.Add("regras.txt ilegível (" + ex.Message + "); usando as regras embutidas."); }
            }
            Carregar(LerEmbutidas());
            FonteRegras = "embutidas no programa";
        }

        public static string LerEmbutidas()
        {
            using (Stream st = typeof(Regras).Assembly.GetManifestResourceStream("regras.txt"))
            {
                if (st == null) return "";
                using (StreamReader r = new StreamReader(st, Encoding.UTF8)) return r.ReadToEnd();
            }
        }

        static readonly System.Text.RegularExpressions.Regex RX_PACOTE =
            new System.Text.RegularExpressions.Regex("^[A-Za-z0-9_]+(\\.[A-Za-z0-9_]+)+$");
        static readonly System.Text.RegularExpressions.Regex RX_TRECHO =
            new System.Text.RegularExpressions.Regex("^[a-z0-9._]+$");

        /// <summary>Le o texto das regras e substitui todas as listas de uma vez. Linhas invalidas sao ignoradas (com aviso).</summary>
        public static void Carregar(string txt)
        {
            List<string> mal = new List<string>(), inst = new List<string>(), sis = new List<string>();
            List<string> pal = new List<string>(), iptv = new List<string>(), exc = new List<string>();
            List<MarcaTv> marcas = new List<MarcaTv>();
            Dictionary<string, string> nomes = new Dictionary<string, string>(), desc = new Dictionary<string, string>();
            List<string> avisos = new List<string>();
            nomes["com.mxq.leve"] = "Launcher Leve";
            desc["com.mxq.leve"] = "Launcher Leve: a tela inicial instalada por este programa.";

            string secao = ""; int n = 0;
            foreach (string bruta in (txt ?? "").Replace("\r", "").Split('\n'))
            {
                n++;
                string l = bruta.Trim();
                if (l.Length == 0 || l.StartsWith("#")) continue;
                if (l.StartsWith("[") && l.EndsWith("]")) { secao = l.Substring(1, l.Length - 2).Trim().ToLowerInvariant(); continue; }
                string[] c = l.Split('|');
                for (int k = 0; k < c.Length; k++) c[k] = c[k].Trim();
                string chave = c[0], resto = c.Length > 1 ? c[1] : "";
                bool ehPacote = secao != "palavras_suspeitas" && secao != "pistas_iptv" && secao != "marcas_tv";
                if (ehPacote && !RX_PACOTE.IsMatch(chave)) { avisos.Add("linha " + n + ": pacote inválido \"" + chave + "\""); continue; }
                bool intocavel = Em(NUNCA_MEXER, chave) || Em(PROTEGIDOS, chave);
                switch (secao)
                {
                    case "malware":
                        if (intocavel) { avisos.Add("linha " + n + ": " + chave + " é parte vital/protegida e não pode ser malware"); break; }
                        if (!mal.Contains(chave)) mal.Add(chave);
                        if (resto.Length > 0) nomes[chave] = resto;
                        break;
                    case "instaladores":
                        if (intocavel) { avisos.Add("linha " + n + ": " + chave + " é parte vital/protegida"); break; }
                        if (!inst.Contains(chave)) inst.Add(chave);
                        if (!mal.Contains(chave)) mal.Add(chave);
                        break;
                    case "suspeitos":
                        if (intocavel) { avisos.Add("linha " + n + ": " + chave + " é parte vital/protegida"); break; }
                        desc[chave] = "S|" + (resto.Length > 0 ? resto : "Marcado como suspeito no arquivo de regras.");
                        break;
                    case "apps":
                        if (resto.Length > 0) desc[chave] = resto;
                        break;
                    case "nomes":
                        if (resto.Length > 0) nomes[chave] = resto;
                        break;
                    case "sistema_inutil":
                        if (intocavel) { avisos.Add("linha " + n + ": " + chave + " é parte vital/protegida"); break; }
                        if (!sis.Contains(chave)) sis.Add(chave);
                        break;
                    case "excecoes_android":
                        if (!exc.Contains(chave)) exc.Add(chave);
                        break;
                    case "palavras_suspeitas":
                    case "pistas_iptv":
                        string tr = chave.ToLowerInvariant();
                        if (!RX_TRECHO.IsMatch(tr)) { avisos.Add("linha " + n + ": trecho inválido \"" + chave + "\""); break; }
                        List<string> alvo = secao == "pistas_iptv" ? iptv : pal;
                        if (!alvo.Contains(tr)) alvo.Add(tr);
                        break;
                    case "marcas_tv":
                        string ir = c.Length > 2 ? c[2].ToLowerInvariant() : "";
                        if (ir.Length > 0 && !EnderecoIrValido(ir)) { avisos.Add("linha " + n + ": endereço infravermelho inválido \"" + ir + "\""); ir = ""; }
                        if (chave.Length > 0) marcas.Add(new MarcaTv(chave, resto.Length > 0 ? resto : "HDMI-CEC", ir, c.Length > 3 ? c[3] : ""));
                        break;
                    default:
                        avisos.Add("linha " + n + ": fora de uma seção conhecida ([" + secao + "])");
                        break;
                }
            }
            bool temOutra = false;
            foreach (MarcaTv m in marcas) if (m.Nome == "Outra marca") temOutra = true;
            if (!temOutra) marcas.Add(new MarcaTv("Outra marca", "HDMI-CEC", "", ""));

            MALWARE = mal.ToArray(); INSTALADORES = inst.ToArray(); SISTEMA_INUTIL = sis.ToArray();
            PALAVRAS_SUSPEITAS = pal.ToArray(); IPTV_PISTAS = iptv.ToArray(); EXCECOES_ANDROID = exc.ToArray();
            NOMES = nomes; DESCRICOES = desc; MARCAS = marcas.ToArray(); AvisosRegras = avisos;
        }

        static bool Em(string[] lista, string v)
        {
            foreach (string s in lista) if (s == v) return true;
            return false;
        }

        // ---------- analise de cada app: categoria + explicacao para o usuario ----------
        static string[] EXCECOES_ANDROID = new string[0];
        static string[] PALAVRAS_SUSPEITAS = new string[0];
        static string[] IPTV_PISTAS = new string[0];

        /// <summary>Descricoes de apps conhecidos. "S|" no inicio = suspeito (sai por padrao).</summary>
        public static Dictionary<string, string> DESCRICOES = new Dictionary<string, string>();

        /// <summary>Classifica o app e explica o porque. sistema = app de sistema; instalador = quem instalou.</summary>
        public static Cat Analisar(string pkg, bool sistema, string instalador, out string motivo)
        {
            motivo = "";
            if (Em(PROTEGIDOS, pkg)) { motivo = DESCRICOES.ContainsKey(pkg) ? DESCRICOES[pkg] : "Necessário."; return Cat.Protegido; }
            if (Em(MALWARE, pkg))
            {
                motivo = EhInstalador(pkg) ? "Malware: instala outros apps escondido. Sai primeiro." : "Malware conhecido, encontrado em MXQ infectada.";
                return Cat.Malware;
            }
            if (DESCRICOES.ContainsKey(pkg))
            {
                string t = DESCRICOES[pkg];
                if (t.StartsWith("S|")) { motivo = t.Substring(2); return Cat.Suspeito; }
                motivo = t;
                return Cat.Desconhecido;
            }
            string p = pkg.ToLowerInvariant();
            if (!string.IsNullOrEmpty(instalador) && Em(MALWARE, instalador))
            { motivo = "Foi instalado pelo malware " + instalador + "."; return Cat.Suspeito; }
            if (!sistema && p.StartsWith("com.android.") && !Em(EXCECOES_ANDROID, p))
            { motivo = "Usa nome de app do sistema (com.android...) mas foi instalado por fora: disfarce comum de malware."; return Cat.Suspeito; }
            if (p.StartsWith("om.") || p.StartsWith("cm.") || p.StartsWith("con."))
            { motivo = "Nome de pacote malformado (imita \"com.\"), típico de app pirata ou malware."; return Cat.Suspeito; }
            foreach (string w in PALAVRAS_SUSPEITAS)
                if (p.Contains(w)) { motivo = "Tipo de app (limpador, otimizador, recompensas) que costuma trazer anúncios ou instalar outros apps."; return Cat.Suspeito; }
            foreach (string w in IPTV_PISTAS)
                if (p.Contains(w)) { motivo = "Parece app de canais/filmes (IPTV). Remova se não usa."; return Cat.Desconhecido; }
            if (instalador == "com.android.vending") motivo = "Instalado pela Play Store. Remova se não usa.";
            else motivo = "Sem informação sobre este app. Remova se não usa (o backup guarda uma cópia).";
            return Cat.Desconhecido;
        }

        public static Cat Classificar(string pkg)
        {
            string m; return Analisar(pkg, false, "", out m);
        }

        /// <summary>Le "cmd package query-activities" (todas as telas iniciais instaladas).</summary>
        public static HashSet<string> ParseLaunchers(string txt)
        {
            HashSet<string> r = new HashSet<string>();
            if (txt == null) return r;
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(txt, "packageName=([A-Za-z0-9_.]+)"))
                r.Add(m.Groups[1].Value);
            return r;
        }

        public static bool EhInstalador(string pkg) { return Em(INSTALADORES, pkg); }

        /// <summary>Trava de seguranca: so libera pacotes com nome valido e fora da lista NUNCA_MEXER.</summary>
        public static bool PodeMexer(string pkg)
        {
            if (string.IsNullOrEmpty(pkg)) return false;
            pkg = pkg.Trim();
            if (Em(NUNCA_MEXER, pkg)) return false;
            if (pkg.IndexOf('.') < 0) return false;                       // "android" e similares
            foreach (char c in pkg)
                if (!(char.IsLetterOrDigit(c) || c == '.' || c == '_')) return false; // evita injetar comandos
            return true;
        }

        public static string NomeAmigavel(string pkg)
        {
            if (NOMES.ContainsKey(pkg)) return NOMES[pkg];
            string[] p = pkg.Split('.');
            string ult = p[p.Length - 1];
            if ((ult == "tv" || ult == "app" || ult == "android" || ult.Length <= 3) && p.Length >= 2) ult = p[p.Length - 2] + "." + ult;
            return ult;
        }

        /// <summary>Aceita "192.168.0.10" ou "192.168.0.10:5555". Devolve "ip:porta".</summary>
        public static bool ValidarIp(string entrada, out string device)
        {
            device = null;
            if (entrada == null) return false;
            string s = entrada.Trim();
            if (s.Length == 0) return false;
            string ip = s; int porta = 5555;
            int ix = s.LastIndexOf(':');
            if (ix > 0)
            {
                ip = s.Substring(0, ix);
                if (!int.TryParse(s.Substring(ix + 1), out porta) || porta < 1 || porta > 65535) return false;
            }
            string[] partes = ip.Split('.');
            if (partes.Length != 4) return false;
            foreach (string p in partes)
            {
                int n;
                if (p.Length == 0 || p.Length > 3 || !int.TryParse(p, out n) || n < 0 || n > 255) return false;
            }
            device = ip + ":" + porta;
            return true;
        }

        public static string AndroidDoSdk(int sdk)
        {
            switch (sdk)
            {
                case 19: return "4.4"; case 21: return "5.0"; case 22: return "5.1"; case 23: return "6.0";
                case 24: return "7.0"; case 25: return "7.1"; case 26: return "8.0"; case 27: return "8.1";
                case 28: return "9"; case 29: return "10"; case 30: return "11"; case 31: return "12";
                case 32: return "12L"; case 33: return "13"; case 34: return "14"; case 35: return "15";
                default: return sdk > 0 ? "API " + sdk : "?";
            }
        }

        /// <summary>Nenhuma TV box tem mais que 16 GB de RAM: acima disso o numero foi falsificado.</summary>
        public static bool RamEhFalsa(long totalKb) { return totalKb > 16L * 1024 * 1024; }

        /// <summary>Compara a versao que a caixa mostra com a versao real (pelo nivel de API).</summary>
        public static bool AndroidEhFalso(string informado, int sdk)
        {
            if (sdk <= 0 || string.IsNullOrEmpty(informado)) return false;
            string real = AndroidDoSdk(sdk);
            if (real.StartsWith("API")) return false;
            return informado.Trim().Split('.')[0] != real.Split('.')[0];
        }

        /// <summary>Algumas caixas dao a temperatura em graus (76), outras em miligraus (76000).</summary>
        public static int NormalizarTemp(string bruto)
        {
            long v;
            if (bruto == null || !long.TryParse(bruto.Trim(), out v)) return -1;
            if (v > 1000) v = v / 1000;
            return (int)v;
        }

        /// <summary>Le a saida do "df /data". Funciona mesmo quando o nome do disco quebra a linha.</summary>
        public static bool ParseDf(string saida, out long livreKb, out long totalKb)
        {
            livreKb = 0; totalKb = 0;
            if (string.IsNullOrEmpty(saida)) return false;
            string[] linhas = saida.Replace("\r", "").Split('\n');
            string ultima = null;
            for (int i = linhas.Length - 1; i >= 0; i--)
                if (linhas[i].Trim().Length > 0) { ultima = linhas[i].Trim(); break; }
            if (ultima == null) return false;
            string[] t = ultima.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            int n = t.Length;
            if (n < 5) return false;
            // ... Total Usado Livre Uso% Montagem
            return long.TryParse(t[n - 3], out livreKb) && long.TryParse(t[n - 5], out totalKb);
        }

        public static void ParseMeminfo(string txt, out long totalKb, out long livreKb)
        {
            totalKb = 0; livreKb = 0;
            if (txt == null) return;
            foreach (string l in txt.Replace("\r", "").Split('\n'))
            {
                string[] t = l.Split(new char[] { ' ', '\t', ':' }, StringSplitOptions.RemoveEmptyEntries);
                if (t.Length < 2) continue;
                long v;
                if (!long.TryParse(t[1], out v)) continue;
                if (t[0] == "MemTotal") totalKb = v;
                else if (t[0] == "MemAvailable") livreKb = v;
            }
        }

        /// <summary>Le "pm list packages -3 -i" (pacote + quem instalou).</summary>
        public static List<AppInfo> ParsePacotes(string txt)
        {
            List<AppInfo> r = new List<AppInfo>();
            if (txt == null) return r;
            foreach (string linha in txt.Replace("\r", "").Split('\n'))
            {
                string l = linha.Trim();
                if (!l.StartsWith("package:")) continue;
                l = l.Substring(8);
                AppInfo a = new AppInfo();
                int ix = l.IndexOf(" installer=");
                if (ix >= 0) { a.Installer = l.Substring(ix + 11).Trim(); a.Pkg = l.Substring(0, ix).Trim(); }
                else a.Pkg = l.Trim();
                if (a.Installer == "null") a.Installer = "";
                if (a.Pkg.Length > 0) r.Add(a);
            }
            return r;
        }

        /// <summary>Le "pm list packages" e devolve so os nomes.</summary>
        public static HashSet<string> ParseLista(string txt)
        {
            HashSet<string> r = new HashSet<string>();
            if (txt == null) return r;
            foreach (string linha in txt.Replace("\r", "").Split('\n'))
            {
                string l = linha.Trim();
                if (!l.StartsWith("package:")) continue;
                l = l.Substring(8);
                int sp = l.IndexOf(' ');
                if (sp >= 0) l = l.Substring(0, sp);
                if (l.Length > 0) r.Add(l);
            }
            return r;
        }

        /// <summary>Le a resposta de "resolve-activity" da tela inicial. "" = nao achou.</summary>
        public static string ParseHome(string txt)
        {
            if (txt == null) return "";
            int ix = txt.IndexOf("packageName=");
            if (ix < 0) return "";
            string r = txt.Substring(ix + 12);
            int fim = r.IndexOfAny(new char[] { '\r', '\n', ' ' });
            if (fim >= 0) r = r.Substring(0, fim);
            return r.Trim();
        }

        /// <summary>Le "wm size". Usa o tamanho forcado (Override) se houver, senao o fisico.</summary>
        public static bool ParseWmSize(string txt, out int w, out int h)
        {
            w = 0; h = 0;
            if (txt == null) return false;
            string escolhido = null;
            foreach (string l0 in txt.Replace("\r", "").Split('\n'))
            {
                string l = l0.Trim();
                if (l.StartsWith("Override size:")) escolhido = l.Substring(14);
                else if (l.StartsWith("Physical size:") && escolhido == null) escolhido = l.Substring(14);
            }
            if (escolhido == null) return false;
            string[] p = escolhido.Trim().Split('x');
            return p.Length == 2 && int.TryParse(p[0].Trim(), out w) && int.TryParse(p[1].Trim(), out h) && w > 0 && h > 0;
        }

        /// <summary>Margens em % (laterais, cima/baixo) para o argumento do "wm overscan" (esq,cima,dir,baixo em pixels).</summary>
        public static string MargensArg(int w, int h, int pctLados, int pctVert)
        {
            pctLados = Math.Max(0, Math.Min(15, pctLados)); pctVert = Math.Max(0, Math.Min(15, pctVert));
            int x = (int)Math.Round(w * pctLados / 100.0), y = (int)Math.Round(h * pctVert / 100.0);
            return x + "," + y + "," + x + "," + y;
        }

        /// <summary>Le as margens salvas em /data/system/display_settings.xml e devolve em % (arredondado).</summary>
        public static void ParseOverscanXml(string xml, int w, int h, out int pctLados, out int pctVert)
        {
            pctLados = 0; pctVert = 0;
            if (string.IsNullOrEmpty(xml) || w <= 0 || h <= 0) return;
            System.Text.RegularExpressions.Match l = System.Text.RegularExpressions.Regex.Match(xml, "overscanLeft=\"(\\d+)\"");
            System.Text.RegularExpressions.Match t = System.Text.RegularExpressions.Regex.Match(xml, "overscanTop=\"(\\d+)\"");
            if (l.Success) pctLados = (int)Math.Round(int.Parse(l.Groups[1].Value) * 100.0 / w);
            if (t.Success) pctVert = (int)Math.Round(int.Parse(t.Groups[1].Value) * 100.0 / h);
            pctLados = Math.Min(15, pctLados); pctVert = Math.Min(15, pctVert);
        }

        // ---------- controle da TV ----------
        public class MarcaTv
        {
            public string Nome, Cec, IrConhecido, Obs;
            public MarcaTv(string nome, string cec, string ir, string obs) { Nome = nome; Cec = cec; IrConhecido = ir; Obs = obs; }
            public override string ToString() { return Nome; }
        }

        /// <summary>Marcas de TV: nome do HDMI-CEC no menu e endereco infravermelho ja confirmado (vazio = detectar).</summary>
        public static MarcaTv[] MARCAS = new MarcaTv[0];

        public static bool EnderecoIrValido(string a)
        {
            return a != null && System.Text.RegularExpressions.Regex.IsMatch(a, "^[0-9a-f]{4}$");
        }

        /// <summary>Acha o receptor infravermelho na saida de "getevent -pl" (ignora o "uinput", que e a copia virtual).</summary>
        public static string ParseDispositivoIr(string txt)
        {
            if (txt == null) return "";
            string atual = null, achado = "";
            foreach (string l0 in txt.Replace("\r", "").Split('\n'))
            {
                string l = l0.Trim();
                if (l.StartsWith("add device"))
                {
                    int ix = l.IndexOf("/dev/input/");
                    atual = ix >= 0 ? l.Substring(ix).Trim() : null;
                }
                else if (l.StartsWith("name:") && atual != null)
                {
                    string nome = l.Substring(5).Trim().Trim('"').ToLowerInvariant();
                    bool ehIr = nome.Contains("-ir") || nome.Contains("_ir") || nome.EndsWith("ir") || nome.Contains("remote") || nome.Contains("rc-") || nome.Contains("keypad");
                    if (ehIr && !nome.Contains("uinput") && System.Text.RegularExpressions.Regex.IsMatch(atual, "^/dev/input/event[0-9]+$"))
                    { if (achado == "") achado = atual; }
                    atual = null;
                }
            }
            return achado;
        }

        /// <summary>Extrai os enderecos de controle (ex.: fb04) dos codigos MSC_SCAN gravados. O mais frequente vem primeiro.</summary>
        public static List<string> ParseEnderecosIr(string txt)
        {
            Dictionary<string, int> cont = new Dictionary<string, int>();
            List<string> ordem = new List<string>();
            if (txt != null)
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(txt, "MSC_SCAN\\s+([0-9a-fA-F]{8})\\b"))
                {
                    string a = m.Groups[1].Value.ToLowerInvariant().Substring(2, 4);
                    if (!cont.ContainsKey(a)) { cont[a] = 0; ordem.Add(a); }
                    cont[a]++;
                }
            ordem.Sort(delegate (string x, string y) { return cont[y].CompareTo(cont[x]); });
            return ordem;
        }

        /// <summary>Embrulha um comando para rodar como root pelo su (caixas em que o adb entra como "shell").</summary>
        public static string ComSu(string cmd)
        {
            return "su -c '" + cmd.Replace("'", "'\\''") + "'";
        }

        public static string Tam(long kb)
        {
            if (kb <= 0) return "?";
            if (kb >= 1024L * 1024L) return (kb / 1024.0 / 1024.0).ToString("0.0", new CultureInfo("pt-BR")) + " GB";
            return (kb / 1024) + " MB";
        }
    }
}
