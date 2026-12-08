using System;
using System.Drawing;
using System.Text;
using System.Windows.Automation;

namespace SebFull.Capture
{
    public static class UiTextGrabber
    {
        public static string GrabTextAtPoint(Point screenPoint, int maxAncestorLevels = 3)
        {
            try
            {
                AutomationElement el = AutomationElement.FromPoint(
                    new System.Windows.Point(screenPoint.X, screenPoint.Y));
                if (el == null) return string.Empty;

                string direct = ExtractElementText(el);
                if (!string.IsNullOrWhiteSpace(direct) && direct.Length >= 18)
                {
                    return direct;
                }

                TreeWalker walker = TreeWalker.ControlViewWalker;
                AutomationElement cur = el;
                for (int i = 0; i < maxAncestorLevels && cur != null; i++)
                {
                    cur = walker.GetParent(cur);
                    if (cur == null) break;

                    string combined = CollectChildText(cur, 45);
                    if (!string.IsNullOrWhiteSpace(combined) && combined.Length > direct.Length)
                    {
                        return combined;
                    }
                }

                return direct;
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string ExtractElementText(AutomationElement el)
        {
            if (el.TryGetCurrentPattern(TextPattern.Pattern, out object tpObj))
            {
                string txt = ((TextPattern)tpObj).DocumentRange.GetText(4000);
                if (!string.IsNullOrWhiteSpace(txt)) return txt.Trim();
            }

            if (el.TryGetCurrentPattern(ValuePattern.Pattern, out object vpObj))
            {
                string val = ((ValuePattern)vpObj).Current.Value;
                if (!string.IsNullOrWhiteSpace(val)) return val.Trim();
            }

            return (el.Current.Name ?? string.Empty).Trim();
        }

        private static string CollectChildText(AutomationElement root, int maxNodes)
        {
            var sb = new StringBuilder();
            TreeWalker walker = TreeWalker.ControlViewWalker;
            AutomationElement child = walker.GetFirstChild(root);
            int count = 0;

            while (child != null && count < maxNodes)
            {
                string t = ExtractElementText(child);
                if (!string.IsNullOrWhiteSpace(t))
                {
                    if (sb.Length > 0) sb.AppendLine();
                    sb.Append(t);
                }
                child = walker.GetNextSibling(child);
                count++;
            }

            return sb.ToString().Trim();
        }
    }
}
