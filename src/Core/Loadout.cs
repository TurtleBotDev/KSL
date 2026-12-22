using System;
using System.Collections.Generic;
using System.Linq;

namespace KSL
{
    // Keep the selection with the craft. Only names are stored in the save.
    internal sealed class Loadout
    {
        readonly HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public Loadout(string saved)
        {
            foreach (var token in (saved ?? "assent").Split('|'))
                if (token.Length > 0 && token != ":") names.Add(Uri.UnescapeDataString(token));
        }
        public bool Contains(string name) => names.Contains(name);
        public void Set(string name, bool load)
        {
            if (load) names.Add(name);
            else names.Remove(name);
        }
        public string Serialize() => names.Count==0 ? ":" :
            string.Join("|",names.OrderBy(s=>s).Select(Uri.EscapeDataString));
    }
}
