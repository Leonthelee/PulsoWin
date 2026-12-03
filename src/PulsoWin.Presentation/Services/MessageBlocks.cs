// PulsoWin · MIT · Co-designed with AI coding assistants (Claude & Gemini)
namespace PulsoWin.Presentation.Services;

/// <summary>Bloque del mensaje: párrafo de texto o lista de viñetas.</summary>
public sealed record MessageBlock(bool IsList, IReadOnlyList<string> Lines);

/// <summary>
/// Separa el texto de un aviso en párrafos y listas: cada línea que empieza con «•» es un ítem; las líneas en blanco
/// separan párrafos. Así los textos de siempre (pensados para MessageBox) se ven ordenados en el diálogo nuevo.
/// </summary>
public static class MessageBlocks
{
    public static IReadOnlyList<MessageBlock> Split(string message)
    {
        var blocks = new List<MessageBlock>();
        var paragraph = new List<string>();
        var bullets = new List<string>();

        void FlushParagraph()
        {
            if (paragraph.Count > 0) blocks.Add(new MessageBlock(false, [.. paragraph]));
            paragraph.Clear();
        }

        void FlushBullets()
        {
            if (bullets.Count > 0) blocks.Add(new MessageBlock(true, [.. bullets]));
            bullets.Clear();
        }

        foreach (var raw in message.Replace("\r\n", "\n").Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0)
            {
                FlushParagraph();
                FlushBullets();
            }
            else if (line.StartsWith('•'))
            {
                FlushParagraph();
                bullets.Add(line.TrimStart('•').Trim());
            }
            else
            {
                FlushBullets();
                paragraph.Add(line);
            }
        }
        FlushParagraph();
        FlushBullets();
        return blocks;
    }
}
