// Versao do programa (aparece no titulo da janela e nas propriedades do .exe).
// Ao lancar uma versao nova: mude aqui e crie a tag vX.Y.Z no git.
using System.Reflection;

[assembly: AssemblyTitle("MXQ Otimizador")]
[assembly: AssemblyDescription("Limpeza e otimizacao de TV box Android pela rede (ADB)")]
[assembly: AssemblyProduct("MXQ Otimizador")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace MxqOtimizador
{
    static class Versao
    {
        public const string Texto = "1.0.0";
    }
}
