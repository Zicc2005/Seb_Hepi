using System;
using System.Collections.Generic;
using System.IO;
using System.Xml.Linq;

namespace SebFull.Infra
{
    public static class SebConfigInspector
    {
        public static Dictionary<string, string> ParsePlist(string sebFilePath)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(sebFilePath))
                throw new FileNotFoundException("Không tìm thấy file .seb", sebFilePath);

            XDocument doc = XDocument.Load(sebFilePath);
            XElement dict = doc.Root?.Element("dict");
            if (dict == null) return result;

            string currentKey = null;
            foreach (XElement el in dict.Elements())
            {
                if (el.Name.LocalName == "key")
                {
                    currentKey = el.Value.Trim();
                    continue;
                }

                if (currentKey != null)
                {
                    string val = el.Name.LocalName == "true" ? "true"
                               : el.Name.LocalName == "false" ? "false"
                               : el.Value.Trim();
                    result[currentKey] = val;
                    currentKey = null;
                }
            }
            return result;
        }
    }
}
