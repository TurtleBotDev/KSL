using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace KSL
{
    internal static class Projects
    {
        public static bool Normal(string path) =>
            (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0;

        public static string[] List(string root) =>
            Directory.GetDirectories(root).Where(d => Normal(d) && File.Exists(Path.Combine(d, "main.ts"))
                && Normal(Path.Combine(d, "main.ts"))).OrderBy(d => d).ToArray();

        public static IEnumerable<string> Sources(string dir)
        {
            if (!Normal(dir)) yield break;
            foreach (string file in Directory.GetFiles(dir, "*.ts").OrderBy(x => x))
                if (Normal(file) && file.EndsWith(".ts") && !file.EndsWith(".d.ts")) yield return file;
            foreach (string sub in Directory.GetDirectories(dir).OrderBy(x => x))
            {
                var name = Path.GetFileName(sub);
                if (name == "node_modules" || name.StartsWith(".")) continue;
                foreach (var file in Sources(sub)) yield return file;
            }
        }

        public static string Relative(string dir, string file) => file.Substring(dir.Length+1).Replace('\\','/');

        public static string Snapshot(string folder)
        {
            var pairs = Sources(folder).Select(f => "[" + Engine.Quote(Relative(folder,f)) + "," +
                Engine.Quote(File.ReadAllText(f)) + "]");
            return "[" + string.Join(",", pairs) + "]";
        }

        public static string Create(string root, string name, bool project)
        {
            if (!Regex.IsMatch(name, @"^[a-zA-Z0-9_-]+$") ||
                Regex.IsMatch(name, @"^(con|prn|aux|nul|com\d|lpt\d|node_modules)$", RegexOptions.IgnoreCase))
                throw new Exception("Choose a name using letters, numbers, _ or -");
            if (project)
            {
                root = Path.Combine(root, name);
                if (Directory.Exists(root)) throw new Exception("Program already exists");
                Directory.CreateDirectory(root);
            }
            if (!Normal(root)) throw new Exception("Linked folders are unsupported");
            string file = Path.Combine(root, project ? "main.ts" : name+".ts");
            using (var sw = new StreamWriter(new FileStream(file, FileMode.CreateNew, FileAccess.Write)))
                sw.Write(project ? "import { terminal, wait } from \"ksl\";\n\nexport async function main() {\n    terminal.print(\"Ready\");\n    await wait.tick();\n}\n" : "export {};\n");
            return file;
        }
    }

    // Compare contents as well as timestamps. Editors often replace a file on save.
    internal sealed class Document
    {
        public string FilePath { get; private set; }
        string original;
        public string Text;
        public bool Dirty => Text != original;
        public bool Conflict { get; private set; }

        public void Open(string path)
        {
            if (!Projects.Normal(path)) throw new IOException("Linked files are unsupported");
            var data = File.ReadAllText(path).Replace("\r\n","\n");
            FilePath = path;
            original = Text = data;
            Conflict = false;
        }
        public void Refresh()
        {
            if (!File.Exists(FilePath) || !Projects.Normal(FilePath)) { Conflict = true; return; }
            string disk = File.ReadAllText(FilePath).Replace("\r\n","\n");
            if (disk == Text || !Dirty) { Text = original = disk; Conflict = false; }
            else Conflict = disk != original;
        }
        public void Save(bool overwrite = false)
        {
            Refresh();
            if (Conflict && !overwrite) throw new IOException("File changed outside KSL. Reload or explicitly overwrite.");
            if (File.Exists(FilePath) && !Projects.Normal(FilePath)) throw new IOException("Linked files are unsupported");
            File.WriteAllText(FilePath, Text, new UTF8Encoding(false));
            original = Text;
            Conflict = false;
        }
    }
}
