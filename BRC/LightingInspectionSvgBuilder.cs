// INSPEC.BRC - .NET Framework 4.5 / C# 5
// Stage EMAIL-01A: deterministic, inspection-scoped SVG composition.
// PNG rasterization and SMTP integration are intentionally separate stages.
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;
using System.Web.Script.Serialization;

namespace INSPEC.BRC
{
    public sealed class LightingInspectionSvgBuilder
    {
        private static string S(object value)
        {
            return value == null || value == DBNull.Value ? "" : Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        private static double D(object value, string name)
        {
            double result;
            if (!Double.TryParse(S(value), NumberStyles.Float, CultureInfo.InvariantCulture, out result) ||
                Double.IsNaN(result) || Double.IsInfinity(result))
                throw new DataException("Invalid SVG numeric field: " + name);
            return result;
        }

        private static string F(double value) { return value.ToString("R", CultureInfo.InvariantCulture); }

        private static object Field(DataRow row, string column)
        {
            if (!row.Table.Columns.Contains(column)) throw new DataException("Missing column: " + column);
            return row[column];
        }

        private static string Key(object scheduleId, object lightId)
        {
            return S(scheduleId) + ":" + S(lightId);
        }

        private static string Color(string status)
        {
            return status == "ON" ? "#16834a" : status == "OFF" ? "#c83f3f" : "#9caab7";
        }

        public static Dictionary<string, string> BuildStatusLookup(DataTable checklist)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (DataRow row in checklist.Rows)
            {
                string key = Key(Field(row, "ScheduleID"), Field(row, "LightID"));
                string status = S(Field(row, "LightStatus"));
                if (status != "" && status != "ON" && status != "OFF")
                    throw new DataException("Invalid lighting status: " + status);
                if (result.ContainsKey(key)) throw new DataException("Duplicate schedule/light: " + key);
                result.Add(key, status);
            }
            return result;
        }

        // A single map can be shown for a single schedule. Do not silently combine
        // different schedules: the browser uses activeSchedule + LightID as its key.
        public string Build(DataRow map, DataTable paths, IDictionary<string, string> statuses,
            int scheduleId, byte[] backgroundBytes, string backgroundMimeType)
        {
            if (map == null) throw new ArgumentNullException("map");
            if (paths == null) throw new ArgumentNullException("paths");
            if (statuses == null) throw new ArgumentNullException("statuses");
            double x = D(Field(map, "ViewBoxX"), "ViewBoxX");
            double y = D(Field(map, "ViewBoxY"), "ViewBoxY");
            double width = D(Field(map, "ViewBoxWidth"), "ViewBoxWidth");
            double height = D(Field(map, "ViewBoxHeight"), "ViewBoxHeight");
            if (width <= 0 || height <= 0) throw new DataException("Invalid map viewBox dimensions.");
            string mapId = S(Field(map, "MapID"));
            var ordered = new List<DataRow>();
            foreach (DataRow p in paths.Rows)
                if (S(Field(p, "MapID")) == mapId) ordered.Add(p);
            ordered.Sort(delegate(DataRow a, DataRow b)
            {
                int aRank = S(Field(a, "ShapeType")) == "PATH" ? 0 : 1;
                int bRank = S(Field(b, "ShapeType")) == "PATH" ? 0 : 1;
                if (aRank != bRank) return aRank.CompareTo(bRank);
                return D(Field(a, "DisplayOrder"), "DisplayOrder")
                    .CompareTo(D(Field(b, "DisplayOrder"), "DisplayOrder"));
            });
            if (backgroundBytes == null || backgroundBytes.Length == 0)
                throw new DataException("Map background image is missing; refusing incomplete PNG report.");
            var output = new StringBuilder();
            var settings = new XmlWriterSettings { OmitXmlDeclaration = true, Indent = false };
            using (XmlWriter xml = XmlWriter.Create(output, settings))
            {
                xml.WriteStartElement("svg", "http://www.w3.org/2000/svg");
                xml.WriteAttributeString("viewBox", F(x) + " " + F(y) + " " + F(width) + " " + F(height));
                xml.WriteAttributeString("width", F(width));
                xml.WriteAttributeString("height", F(height));
                xml.WriteStartElement("rect");
                xml.WriteAttributeString("x", F(x)); xml.WriteAttributeString("y", F(y));
                xml.WriteAttributeString("width", F(width)); xml.WriteAttributeString("height", F(height));
                xml.WriteAttributeString("fill", "#e9eff3"); xml.WriteEndElement();
                if (backgroundBytes != null && backgroundBytes.Length > 0)
                {
                    if (backgroundMimeType != "image/png" && backgroundMimeType != "image/jpeg")
                        throw new ArgumentException("Only PNG/JPEG map backgrounds are supported.", "backgroundMimeType");
                    xml.WriteStartElement("image");
                    xml.WriteAttributeString("href", "http://www.w3.org/1999/xlink",
                        "data:" + backgroundMimeType + ";base64," + Convert.ToBase64String(backgroundBytes));
                    xml.WriteAttributeString("x", F(x)); xml.WriteAttributeString("y", F(y));
                    xml.WriteAttributeString("width", F(width)); xml.WriteAttributeString("height", F(height));
                    xml.WriteAttributeString("preserveAspectRatio", "none");
                    xml.WriteEndElement();
                }
                foreach (DataRow p in ordered)
                {
                    string shape = S(Field(p, "ShapeType"));
                    if (shape != "PATH" && shape != "CIRCLE")
                        throw new NotSupportedException("Unsupported map ShapeType: " + shape);
                    string lightId = S(Field(p, "LightID"));
                    string status;
                    if (!statuses.TryGetValue(Key(scheduleId, lightId), out status))
                        throw new DataException("Missing checklist status for ScheduleID=" + scheduleId + ", LightID=" + lightId);
                    string color = Color(status);
                    double strokeWidth = p.Table.Columns.Contains("StrokeWidth") && p["StrokeWidth"] != DBNull.Value
                        ? D(p["StrokeWidth"], "StrokeWidth") : 2;
                    if (strokeWidth <= 0) strokeWidth = 2;
                    if (shape == "PATH")
                    {
                        xml.WriteStartElement("path");
                        xml.WriteAttributeString("d", S(Field(p, "SvgPathData")));
                        xml.WriteAttributeString("stroke", color);
                        xml.WriteAttributeString("stroke-width", F(strokeWidth));
                        xml.WriteAttributeString("stroke-linecap", "round");
                        xml.WriteAttributeString("stroke-linejoin", "round");
                        xml.WriteAttributeString("fill", "none");
                    }
                    else
                    {
                        string json = S(Field(p, "ShapeAttributes"));
                        Dictionary<string, object> attrs;
                        try
                        {
                            attrs = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
                        }
                        catch (Exception ex)
                        {
                            throw new DataException("Invalid CIRCLE ShapeAttributes for MapPathID=" +
                                S(Field(p, "MapPathID")), ex);
                        }
                        if (attrs == null || !attrs.ContainsKey("cx") || !attrs.ContainsKey("cy") || !attrs.ContainsKey("r"))
                            throw new DataException("Incomplete CIRCLE coordinates for MapPathID=" + S(Field(p, "MapPathID")));
                        double cx = D(attrs["cx"], "cx");
                        double cy = D(attrs["cy"], "cy");
                        double radius = D(attrs["r"], "r");
                        if (radius <= 0) throw new DataException("CIRCLE radius must be positive.");
                        xml.WriteStartElement("circle");
                        xml.WriteAttributeString("cx", F(cx));
                        xml.WriteAttributeString("cy", F(cy));
                        xml.WriteAttributeString("r", F(radius));
                        xml.WriteAttributeString("stroke", "#ffffff");
                        xml.WriteAttributeString("stroke-width", "1.5");
                        xml.WriteAttributeString("fill", color);
                    }
                    xml.WriteEndElement();
                }
                xml.WriteEndElement();
            }
            return output.ToString();
        }
    }
}
