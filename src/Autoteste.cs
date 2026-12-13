// Autoteste: confere regras, travas e leitura das respostas; com IP, le a caixa real sem alterar nada.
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
    static class Autoteste
    {
        static StringBuilder rel = new StringBuilder();
        static int falhas, ok;

        static void Checa(string nome, bool cond, string detalhe)
        {
            if (cond) ok++; else falhas++;
            rel.AppendLine((cond ? "  [OK]    " : "  [FALHA] ") + nome + (cond || detalhe == null ? "" : "   -> " + detalhe));
        }
        static void Checa(string nome, bool cond) { Checa(nome, cond, null); }
        static void Igual(string nome, object esperado, object obtido)
        {
            Checa(nome, object.Equals(esperado, obtido), "esperado [" + esperado + "], obtido [" + obtido + "]");
        }

        public static int Rodar(string ip)
        {
            string dir = Path.GetDirectoryName(Application.ExecutablePath);
            rel.AppendLine("AUTOTESTE MXQ Otimizador - " + DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"));
            rel.AppendLine();

            // ---------- 1. arquivos do pacote ----------
            rel.AppendLine("1. Arquivos do pacote");
            Checa("adb.exe ao lado do programa", File.Exists(Path.Combine(dir, "adb.exe")));
            Checa("AdbWinApi.dll", File.Exists(Path.Combine(dir, "AdbWinApi.dll")));
            Checa("AdbWinUsbApi.dll", File.Exists(Path.Combine(dir, "AdbWinUsbApi.dll")));
            Checa("recursos\\LauncherLeve.apk", File.Exists(Path.Combine(dir, "recursos\\LauncherLeve.apk")));
            Checa("recursos\\TerminalEmulator.apk", File.Exists(Path.Combine(dir, "recursos\\TerminalEmulator.apk")));
            Checa("recursos\\limpeza.sh", File.Exists(Path.Combine(dir, "recursos\\limpeza.sh")));
            Checa("regras.txt ao lado do programa (editavel)", File.Exists(Path.Combine(dir, "regras.txt")));
            string sh = Path.Combine(dir, "recursos\\limpeza.sh");
            if (File.Exists(sh)) Checa("limpeza.sh sem quebra de linha do Windows (CRLF)", File.ReadAllText(sh).IndexOf('\r') < 0);

            // ---------- 2. travas de seguranca ----------
            rel.AppendLine(); rel.AppendLine("2. Travas de seguranca");
            Checa("nunca mexe em 'android' (sistema inteiro)", !Regras.PodeMexer("android"));
            Checa("nunca mexe na interface do sistema", !Regras.PodeMexer("com.android.systemui"));
            Checa("nunca mexe em Configuracoes", !Regras.PodeMexer("com.android.settings"));
            Checa("UniTV pode ser removido se voce quiser", Regras.PodeMexer("com.unitvnet.tvod"));
            Checa("Terminal pode ser removido se voce quiser", Regras.PodeMexer("jackpal.androidterm"));
            Checa("nunca mexe no Launcher Leve", !Regras.PodeMexer("com.mxq.leve"));
            Checa("nunca mexe no SuperSU", !Regras.PodeMexer("eu.chainfire.supersu"));
            Checa("bloqueia nome vazio", !Regras.PodeMexer(""));
            Checa("bloqueia tentativa de injetar comando", !Regras.PodeMexer("com.x;reboot"));
            Checa("bloqueia espacos no nome", !Regras.PodeMexer("com.x rm"));
            Checa("permite remover malware conhecido", Regras.PodeMexer("com.lssa.service"));
            Checa("permite desativar launcher antigo", Regras.PodeMexer("com.droidlogic.mboxlauncher"));
            foreach (string m in Regras.MALWARE) Checa("malware removivel: " + m, Regras.PodeMexer(m));
            foreach (string p in Regras.PROTEGIDOS) Checa("protegido intocavel: " + p, !Regras.PodeMexer(p));
            foreach (string s in Regras.SISTEMA_INUTIL) Checa("sistema inutil desativavel: " + s, Regras.PodeMexer(s));
            bool sobrepoe = false;
            foreach (string m in Regras.MALWARE) foreach (string n in Regras.NUNCA_MEXER) if (m == n) sobrepoe = true;
            Checa("nenhum malware esta na lista de intocaveis", !sobrepoe);

            // ---------- 2b. arquivo de regras ----------
            rel.AppendLine(); rel.AppendLine("2b. Arquivo de regras");
            rel.AppendLine("     regras em uso: " + Regras.FonteRegras);
            Checa("regras embutidas no programa", Regras.LerEmbutidas().Contains("[malware]"));
            Checa("regras em uso sem avisos", Regras.AvisosRegras.Count == 0, string.Join(" / ", Regras.AvisosRegras.ToArray()));
            Checa("regras: malware carregado", Regras.MALWARE.Length >= 11, Regras.MALWARE.Length.ToString());
            Checa("regras: marcas de TV carregadas", Regras.MARCAS.Length >= 2 && Regras.MARCAS[0].Nome == "LG");
            Regras.Carregar("[malware]\ncom.teste.mal | Teste\nandroid | x\ncom.android.settings\ncom.mxq.leve\ncom.x;reboot\n" +
                            "[suspeitos]\ncom.teste.sus | motivo\n[sistema_inutil]\ncom.android.systemui\n" +
                            "[palavras_suspeitas]\nRM -RF\n[marcas_tv]\nMarcaX | CEC-X | zz99 | obs\n[desconhecida]\ncom.a.b\n");
            Checa("regras: le malware novo do arquivo", Array.IndexOf(Regras.MALWARE, "com.teste.mal") >= 0 && Regras.NomeAmigavel("com.teste.mal") == "Teste");
            Checa("regras: NAO aceita o sistema como malware", Array.IndexOf(Regras.MALWARE, "android") < 0 && Array.IndexOf(Regras.MALWARE, "com.android.settings") < 0);
            Checa("regras: NAO aceita o Launcher Leve como malware", Array.IndexOf(Regras.MALWARE, "com.mxq.leve") < 0);
            Checa("regras: NAO aceita desativar a interface do sistema", Array.IndexOf(Regras.SISTEMA_INUTIL, "com.android.systemui") < 0);
            Checa("regras: rejeita comando no nome", Array.IndexOf(Regras.MALWARE, "com.x;reboot") < 0);
            string ms; Igual("regras: suspeito do arquivo", Cat.Suspeito, Regras.Analisar("com.teste.sus", false, "", out ms));
            Checa("regras: endereco infravermelho invalido e descartado", Regras.MARCAS[0].Nome == "MarcaX" && Regras.MARCAS[0].IrConhecido == "");
            Checa("regras: sempre existe 'Outra marca'", Regras.MARCAS[Regras.MARCAS.Length - 1].Nome == "Outra marca");
            Checa("regras: linhas ruins viram aviso", Regras.AvisosRegras.Count >= 6, Regras.AvisosRegras.Count.ToString());
            Regras.Carregar("");
            Checa("regras: arquivo vazio nao quebra (so trava de seguranca)", Regras.MALWARE.Length == 0 && !Regras.PodeMexer("android"));
            Regras.CarregarPadrao();
            Checa("regras: volta ao normal", Regras.MALWARE.Length >= 11 && Regras.AvisosRegras.Count == 0);

            // ---------- 3. classificacao ----------
            rel.AppendLine(); rel.AppendLine("3. Classificacao");
            Igual("malware", Cat.Malware, Regras.Classificar("com.lssa.service"));
            Igual("instalador oculto e malware", Cat.Malware, Regras.Classificar("com.android.netservice"));
            Igual("Launcher Leve e o unico protegido", Cat.Protegido, Regras.Classificar("com.mxq.leve"));
            // analise com os apps reais da caixa Android 10 (cupid)
            string mo;
            Igual("Chrome nao e acusado", Cat.Desconhecido, Regras.Analisar("com.android.chrome", false, "", out mo));
            Igual("com.android.* instalado por fora = suspeito (keychain2d)", Cat.Suspeito, Regras.Analisar("com.android.keychain2d", false, "", out mo));
            Igual("com.android.* instalado por fora = suspeito (play.ex)", Cat.Suspeito, Regras.Analisar("com.android.play.ex", false, "", out mo));
            Igual("parecido com malware conhecido = suspeito", Cat.Suspeito, Regras.Analisar("com.android.assistant.setting.pro", false, "", out mo));
            Igual("pacote malformado (om.) = suspeito", Cat.Suspeito, Regras.Analisar("om.giggle.gigglegrove", false, "", out mo));
            Igual("otimizador = suspeito", Cat.Suspeito, Regras.Analisar("com.systemoptimizer.tool", false, "", out mo));
            Igual("recompensas = suspeito", Cat.Suspeito, Regras.Analisar("com.earn.rewards", false, "", out mo));
            Igual("loja alternativa = suspeito", Cat.Suspeito, Regras.Analisar("com.simple.appstore.flymarket", false, "", out mo));
            Igual("instalado por malware = suspeito", Cat.Suspeito, Regras.Analisar("com.qualquer.app", false, "com.android.netservice", out mo));
            Igual("IPTV = app comum", Cat.Desconhecido, Regras.Analisar("com.world.youcinetv", false, "", out mo));
            Checa("IPTV recebe explicacao", mo.Contains("IPTV"));
            Igual("AirScreen = app comum", Cat.Desconhecido, Regras.Analisar("com.ionitech.airscreen", false, "", out mo));
            Igual("UniTV agora pode sair (app comum)", Cat.Desconhecido, Regras.Analisar("com.unitvnet.tvod", false, "", out mo));
            Igual("app de sistema com.android nao vira suspeito", Cat.Desconhecido, Regras.Analisar("com.android.gallery3d", true, "", out mo));
            Checa("todo app recebe explicacao", Regras.Analisar("com.x.y", false, "", out mo) == Cat.Desconhecido && mo.Length > 10);
            HashSet<string> telasT = Regras.ParseLaunchers("Activity #0:\n  ActivityInfo:\n    packageName=com.longtv.mxqlauncher\nActivity #1:\n    packageName=com.android.tv.settings\n");
            Checa("acha as telas iniciais instaladas", telasT.Contains("com.longtv.mxqlauncher") && telasT.Count == 2);
            Igual("app qualquer desconhecido", Cat.Desconhecido, Regras.Classificar("com.yyt.zapptv"));
            Checa("netservice e tratado como instalador (sai primeiro)", Regras.EhInstalador("com.android.netservice"));
            Igual("nome amigavel UniTV", "UniTV", Regras.NomeAmigavel("com.unitvnet.tvod"));
            Igual("nome amigavel generico", "player", Regras.NomeAmigavel("com.example.player"));
            int tw, th;
            Checa("tela: tamanho fisico", Regras.ParseWmSize("Physical size: 1920x1080\r\n", out tw, out th) && tw == 1920 && th == 1080);
            Checa("tela: usa o tamanho forcado", Regras.ParseWmSize("Physical size: 1920x1080\nOverride size: 1280x720", out tw, out th) && tw == 1280 && th == 720);
            Checa("tela: resposta invalida", !Regras.ParseWmSize("erro", out tw, out th));
            Igual("margens 3% em 1080p", "58,32,58,32", Regras.MargensArg(1920, 1080, 3, 3));
            Igual("margens nunca passam de 15%", "288,162,288,162", Regras.MargensArg(1920, 1080, 90, 40));
            Igual("margens zero", "0,0,0,0", Regras.MargensArg(1280, 720, 0, -5));
            int oml, omv;
            Regras.ParseOverscanXml("<display name=\"local:0\" overscanLeft=\"58\" overscanTop=\"32\" overscanRight=\"58\" overscanBottom=\"32\" />", 1920, 1080, out oml, out omv);
            Checa("le margens salvas na caixa", oml == 3 && omv == 3, oml + "/" + omv);
            Regras.ParseOverscanXml("", 1920, 1080, out oml, out omv);
            Checa("sem margens salvas = 0", oml == 0 && omv == 0);
            // controle da TV: amostras reais gravadas na MXQ (controle da caixa = fe01, controle LG = fb04)
            string pl = "add device 1: /dev/input/event3\n  name:     \"sunxi-ir-uinput\"\nadd device 2: /dev/input/event2\n  name:     \"sunxi-ir\"\nadd device 3: /dev/input/event1\n  name:     \"Usb KeyBoard Usb KeyBoard\"\n";
            Igual("acha o receptor infravermelho (nao o uinput)", "/dev/input/event2", Regras.ParseDispositivoIr(pl));
            Igual("sem receptor", "", Regras.ParseDispositivoIr("add device 1: /dev/input/event0\n  name: \"Usb KeyBoard\"\n"));
            string ge = "/dev/input/event2: EV_MSC       MSC_SCAN             01fb0403\r\n/dev/input/event2: EV_SYN SYN_REPORT 00000000\r\n" +
                        "/dev/input/event2: EV_MSC       MSC_SCAN             00fb0403\r\n/dev/input/event2: EV_MSC MSC_SCAN 01fe0151\r\n";
            List<string> ends = Regras.ParseEnderecosIr(ge);
            Checa("le enderecos do controle", ends.Count == 2 && ends[0] == "fb04" && ends[1] == "fe01", string.Join(",", ends.ToArray()));
            Checa("nenhum sinal = lista vazia", Regras.ParseEnderecosIr("").Count == 0);
            Checa("endereco valido", Regras.EnderecoIrValido("fb04"));
            Checa("bloqueia endereco com comando", !Regras.EnderecoIrValido("fb04;rm"));
            Checa("bloqueia endereco curto", !Regras.EnderecoIrValido("fb"));
            Checa("LG tem mapa conhecido fb04", Regras.MARCAS[0].Nome == "LG" && Regras.MARCAS[0].IrConhecido == "fb04");
            bool marcasOk = true; foreach (Regras.MarcaTv mk in Regras.MARCAS) if (mk.IrConhecido.Length > 0 && !Regras.EnderecoIrValido(mk.IrConhecido)) marcasOk = false;
            Checa("enderecos das marcas sao validos", marcasOk);
            Checa("nenhuma marca usa o mapa do controle da caixa (fe01)", Array.TrueForAll(Regras.MARCAS, delegate (Regras.MarcaTv mk2) { return mk2.IrConhecido != "fe01"; }));
            Igual("su: comando simples", "su -c 'id'", Regras.ComSu("id"));
            Igual("su: aspas simples protegidas", "su -c 'echo '\\''a b'\\'''", Regras.ComSu("echo 'a b'"));
            Igual("nome curto ganha prefixo", "zapp.tv", Regras.NomeAmigavel("com.zapp.tv"));

            // ---------- 4. validacao de IP ----------
            rel.AppendLine(); rel.AppendLine("4. Validacao do IP digitado");
            string d;
            Checa("192.168.0.50", Regras.ValidarIp("192.168.0.50", out d) && d == "192.168.0.50:5555", d);
            Checa("192.168.0.50:5555", Regras.ValidarIp("192.168.0.50:5555", out d) && d == "192.168.0.50:5555", d);
            Checa("com espacos em volta", Regras.ValidarIp("  10.0.0.5 ", out d) && d == "10.0.0.5:5555", d);
            Checa("rejeita 300.1.1.1", !Regras.ValidarIp("300.1.1.1", out d));
            Checa("rejeita IP incompleto", !Regras.ValidarIp("192.168.1", out d));
            Checa("rejeita texto", !Regras.ValidarIp("abc", out d));
            Checa("rejeita vazio", !Regras.ValidarIp("", out d));
            Checa("rejeita porta invalida", !Regras.ValidarIp("1.2.3.4:99999", out d));
            Checa("rejeita comando junto do IP", !Regras.ValidarIp("1.2.3.4; reboot", out d));

            // ---------- 5. leitura das respostas da caixa (saidas reais da MXQ) ----------
            rel.AppendLine(); rel.AppendLine("5. Leitura das respostas da caixa (amostras reais da MXQ)");
            long livre, total;
            string dfQuebrado = "Filesystem           1K-blocks      Used Available Use% Mounted on\r\n/dev/block/by-name/UDISK\r\n                       4298788   1132384   3150020  26% /data\r\n";
            Checa("df com linha quebrada (o caso que deu 0 MB)", Regras.ParseDf(dfQuebrado, out livre, out total) && livre == 3150020 && total == 4298788, livre + "/" + total);
            string dfNormal = "Filesystem 1K-blocks Used Available Use% Mounted on\n/dev/block/mmcblk0p1 4298788 1132384 3150020 26% /data";
            Checa("df em uma linha", Regras.ParseDf(dfNormal, out livre, out total) && livre == 3150020 && total == 4298788, livre + "/" + total);
            Checa("df vazio nao quebra", !Regras.ParseDf("", out livre, out total));

            long mt, ml;
            Regras.ParseMeminfo("MemTotal:       536870912 kB\r\nMemFree:          161504 kB\r\nMemAvailable:     266668 kB\r\n", out mt, out ml);
            Igual("RAM total lida", 536870912L, mt);
            Igual("RAM livre lida", 266668L, ml);
            Checa("detecta RAM falsa (512 GB)", Regras.RamEhFalsa(mt));
            Checa("RAM real de 1 GB nao e falsa", !Regras.RamEhFalsa(1024L * 1024));

            Igual("Android real do SDK 24", "7.0", Regras.AndroidDoSdk(24));
            Checa("detecta Android falso (diz 13.1, e 7.0)", Regras.AndroidEhFalso("13.1", 24));
            Checa("Android verdadeiro nao e acusado", !Regras.AndroidEhFalso("7.0", 24));
            Checa("Android 7.1.2 com SDK 25 nao e acusado", !Regras.AndroidEhFalso("7.1.2", 25));

            Igual("temperatura em graus", 76, Regras.NormalizarTemp("76"));
            Igual("temperatura em miligraus", 76, Regras.NormalizarTemp("76000"));
            Igual("temperatura ilegivel", -1, Regras.NormalizarTemp("abc"));

            List<AppInfo> pk = Regras.ParsePacotes("package:com.lssa.service  installer=com.android.netservice\r\npackage:com.unitvnet.tvod  installer=com.android.packageinstaller\r\npackage:com.hopper.rsshub.stb  installer=null\r\n\r\n");
            Igual("lista de apps: quantidade", 3, pk.Count);
            if (pk.Count == 3)
            {
                Igual("lista de apps: pacote", "com.lssa.service", pk[0].Pkg);
                Igual("lista de apps: instalador", "com.android.netservice", pk[0].Installer);
                Igual("lista de apps: instalador nulo", "", pk[2].Installer);
            }
            HashSet<string> ls = Regras.ParseLista("package:android\r\npackage:com.android.settings\r\n");
            Checa("lista simples", ls.Contains("android") && ls.Contains("com.android.settings") && ls.Count == 2);

            Igual("tela inicial = Launcher Leve", "com.mxq.leve", Regras.ParseHome("priority=0\r\n  ActivityInfo:\r\n    name=com.mxq.leve.Home\r\n    packageName=com.mxq.leve\r\n"));
            string homeAmbiguo = Regras.ParseHome("    packageName=android\r\n");
            Igual("tela inicial ambigua devolve 'android'", "android", homeAmbiguo);
            Checa("...e 'android' NUNCA seria desativado", !Regras.PodeMexer(homeAmbiguo));
            Igual("sem tela inicial", "", Regras.ParseHome("No activity found"));

            Igual("tamanho em GB", "3,0 GB", Regras.Tam(3150020));
            Igual("tamanho em MB", "488 MB", Regras.Tam(500000));

            // ---------- 6. caixa real (somente leitura) ----------
            if (!string.IsNullOrEmpty(ip))
            {
                rel.AppendLine(); rel.AppendLine("6. Caixa real em " + ip + " (somente leitura, nada e alterado)");
                string dev;
                if (!Regras.ValidarIp(ip, out dev)) Checa("IP valido", false, ip);
                else
                {
                    Motor m = new Motor(Path.Combine(dir, "adb.exe"));
                    bool root; string modelo, erro;
                    bool con = m.Conectar(dev, out root, out modelo, out erro);
                    Checa("conecta", con, "erro: " + erro);
                    if (con)
                    {
                        Checa("tem root", root);
                        rel.AppendLine("     acesso root: " + (m.UsarSu ? "pelo su (adb entra como shell)" : "direto (adb ja e root)"));
                        Checa("responde ao ping", m.Ping());
                        Hw h = m.LerHardware();
                        rel.AppendLine("     modelo=" + h.Modelo + "  plataforma=" + h.Plataforma + "  android real=" + h.AndroidReal + " (informa " + h.AndroidInformado + ")");
                        rel.AppendLine("     RAM total informada=" + Regras.Tam(h.RamTotalKb) + "  livre=" + Regras.Tam(h.RamLivreKb) + "  disco livre=" + Regras.Tam(h.DiscoLivreKb) + " de " + Regras.Tam(h.DiscoTotalKb) + "  temp=" + h.TempC + "C");
                        Checa("leu RAM livre", h.RamLivreKb > 0);
                        Checa("leu disco (nao pode ser 0)", h.DiscoLivreKb > 0 && h.DiscoTotalKb > 0);
                        Checa("leu versao real do Android", h.Sdk > 0);
                        List<AppInfo> apps = m.Varrer();
                        rel.AppendLine("     apps encontrados: " + apps.Count);
                        foreach (AppInfo a in apps)
                            rel.AppendLine("       - " + a.Categoria.ToString().PadRight(13) + (a.TelaInicial ? "[TELA] " : "") + (a.Sistema ? "sistema " : "usuario ") + (a.Desativado ? "desativado " : "ativo      ") + a.Pkg + "  (" + a.Nome + ")");
                        bool temUni = false; foreach (AppInfo a in apps) if (a.Pkg == "com.unitvnet.tvod") temUni = true;
                        rel.AppendLine("     UniTV instalado: " + (temUni ? "sim" : "nao"));
                        foreach (AppInfo a in apps) if (a.TelaInicial) rel.AppendLine("     tela inicial detectada: " + a.Pkg);
                        string home = Regras.ParseHome(m.Shell("cmd package resolve-activity -a android.intent.action.MAIN -c android.intent.category.HOME"));
                        rel.AppendLine("     tela inicial atual: " + home);
                        rel.AppendLine("     busybox (limpeza automatica): " + (m.Shell("[ -x /sbin/busybox ] && echo BB_OK").Contains("BB_OK") ? "sim" : "nao - essa opcao nao funciona nesta caixa"));
                        string vig = m.Shell("[ -f /data/local/limpeza/limpeza.sh ] && /sbin/busybox sh /data/local/limpeza/limpeza.sh status");
                        rel.AppendLine("     vigia: " + (vig.Contains("ATIVO") ? "ATIVO" : (vig.Length > 0 ? "parado" : "nao instalado")));
                        rel.AppendLine("     /system gravavel agora: " + (m.Shell("mount | grep ' /system '").Contains("(rw") ? "SIM (atencao)" : "nao"));
                    }
                }
            }

            rel.AppendLine();
            rel.AppendLine("RESULTADO: " + ok + " ok, " + falhas + " falha(s).");
            string arq = Path.Combine(dir, "autoteste.txt");
            File.WriteAllText(arq, rel.ToString(), Encoding.UTF8);
            return falhas;
        }
    }
}
