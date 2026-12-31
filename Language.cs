using System;
using System.IO;

namespace SuperlightPair
{
    /// <summary>One text in both languages. It shows itself in the language chosen at that moment.</summary>
    public sealed class Txt
    {
        public readonly string En, Sq;
        public Txt(string en, string sq) { En = en; Sq = sq; }
        public static implicit operator Txt(string same) { return new Txt(same, same); }
        public static Txt operator +(Txt a, Txt b) { return new Txt(a.En + b.En, a.Sq + b.Sq); }
        public override string ToString() { return Language.Albanian ? Sq : En; }

        /// <summary>The text to show for an error; Windows' own messages stay as they are.</summary>
        public static Txt Of(Exception e) { var known = e as AppError; return known != null ? known.Text : (Txt)e.Message; }
    }

    /// <summary>An error written for the person using the program.</summary>
    public class AppError : InvalidOperationException
    {
        public readonly Txt Text;
        public AppError(string en, string sq) : base(en) { Text = new Txt(en, sq); }
    }

    /// <summary>The chosen language: English unless Albanian was chosen before.</summary>
    public static class Language
    {
        const string FileName = "superlight-pair.lang";
        public static bool Albanian;

        public static void Load(params string[] folders)
        {
            foreach (string folder in folders)
            {
                try { string path = Path.Combine(folder, FileName); if (File.Exists(path)) { Albanian = File.ReadAllText(path).Trim() == "sq"; return; } }
                catch (Exception) { }
            }
        }

        public static void Save(params string[] folders)
        {
            foreach (string folder in folders)
            {
                try { File.WriteAllText(Path.Combine(folder, FileName), Albanian ? "sq" : "en"); return; }
                catch (Exception) { } // a read-only folder: try the next one
            }
        }
    }
}
