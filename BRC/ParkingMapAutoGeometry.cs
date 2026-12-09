// INSPEC Parking only. C# 5 / .NET Framework 4.5 / SQL Server 2008 R2+.
// Transactional resize for a CLONED, CURRENT Parking map. Never changes SlotID or MapID.
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace INSPEC.BRC
{
    public sealed class ParkingMapAutoGeometry : WAL.BR.BRInteractionBase
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static readonly Regex Path = new Regex(@"^\s*M\s+(-?\d+(?:\.\d+)?)\s+(-?\d+(?:\.\d+)?)(?:\s+L\s+(-?\d+(?:\.\d+)?)\s+(-?\d+(?:\.\d+)?))+\s*Z?\s*$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
        private static readonly Regex Token = new Regex(@"[MLZ]|[-+]?(?:\d*\.\d+|\d+\.?\d*)(?:[eE][-+]?\d+)?", RegexOptions.CultureInvariant);
        private static decimal D(object value) { return Convert.ToDecimal(value, Inv); }
        private static string F(decimal value) { return Math.Round(value, 4, MidpointRounding.AwayFromZero).ToString("0.####", Inv); }
        private static SqlParameter P(string name, SqlDbType type, object value)
        { return new SqlParameter(name, type) { Value = value ?? DBNull.Value }; }
        private static object Scalar(SqlConnection c, SqlTransaction tx, string sql, params SqlParameter[] ps)
        { using (var q = new SqlCommand(sql, c, tx)) { q.Parameters.AddRange(ps); return q.ExecuteScalar(); } }
        private static int Execute(SqlConnection c, SqlTransaction tx, string sql, params SqlParameter[] ps)
        { using (var q = new SqlCommand(sql, c, tx)) { q.Parameters.AddRange(ps); return q.ExecuteNonQuery(); } }
        private static string TransformPath(string raw, decimal ox, decimal oy, decimal sx, decimal sy, decimal dx, decimal dy)
        {
            if (String.IsNullOrWhiteSpace(raw) || !Path.IsMatch(raw))
                throw new InvalidOperationException("SVG path tidak memenuhi format absolute M/L/Z; migrasi ditolak.");
            MatchCollection parts = Token.Matches(raw);
            var output = new StringBuilder(); int pos = 0; int coords = 0;
            foreach (Match m in parts)
            {
                string token = m.Value;
                if (token == "M" || token == "L" || token == "Z") { output.Append(token).Append(' '); continue; }
                decimal n;
                if (!Decimal.TryParse(token, NumberStyles.Float, Inv, out n))
                    throw new InvalidOperationException("Koordinat SVG invalid.");
                n = coords % 2 == 0 ? ox + (n - ox) * sx + dx : oy + (n - oy) * sy + dy;
                output.Append(F(n)).Append(' '); coords++; pos++;
            }
            if (pos < 6 || coords % 2 != 0) throw new InvalidOperationException("Polygon harus memiliki minimal 3 titik.");
            return output.ToString().TrimEnd();
        }
        private static string TransformCircle(string raw, decimal ox, decimal oy, decimal sx, decimal sy, decimal dx, decimal dy)
        {
            var ser = new JavaScriptSerializer();
            Dictionary<string, object> dict = ser.Deserialize<Dictionary<string, object>>(raw ?? "{}");
            if (dict == null || !dict.ContainsKey("cx") || !dict.ContainsKey("cy") || !dict.ContainsKey("r"))
                throw new InvalidOperationException("Atribut circle tidak lengkap.");
            decimal cx = D(dict["cx"]), cy = D(dict["cy"]), r = D(dict["r"]);
            if (r <= 0) throw new InvalidOperationException("Radius circle invalid.");
            dict["cx"] = ox + (cx - ox) * sx + dx; dict["cy"] = oy + (cy - oy) * sy + dy;
            // For anisotropic image changes, circle radius is scaled conservatively by geometric mean.
            dict["r"] = Math.Round(r * (decimal)Math.Sqrt((double)(sx * sy)), 4);
            return ser.Serialize(dict);
        }
        private sealed class Shape { public int Id; public string Kind; public string Svg; public string Attributes; }

        // SCALE_XY means full map was resized; EXTEND_BOTTOM leaves geometry at exact old coordinates.
        // Hard guard: only current cloned maps (MapVersion > 1); old historical map is untouched.
        public int Apply(string company, string location, int mapID, string mapName, string description,
            string imagePath, int newWidth, int newHeight, bool isActive, string actor, string mode,
            decimal autoSx, decimal autoSy, decimal autoDx, decimal autoDy)
        {
            if (String.IsNullOrWhiteSpace(company) || String.IsNullOrWhiteSpace(location) ||
                String.IsNullOrWhiteSpace(actor) || String.IsNullOrWhiteSpace(mapName) ||
                String.IsNullOrWhiteSpace(imagePath) || mapID <= 0 || newWidth < 1 || newHeight < 1 ||
                newWidth > 10000 || newHeight > 10000 || (long)newWidth * newHeight > 50000000L ||
                (mode != "SCALE_XY" && mode != "EXTEND_BOTTOM" && mode != "AUTO_ALIGN"))
                throw new ArgumentException("Invalid Parking geometry migration request.");
            if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
            try
            {
                using (SqlTransaction tx = _mainConnection.BeginTransaction(IsolationLevel.Serializable))
                {
                    try
                    {
                        decimal oldX, oldY, oldW, oldH; int version;
                        using (var cmd = new SqlCommand(@"SELECT ViewBoxX,ViewBoxY,ViewBoxWidth,ViewBoxHeight,MapVersion
                            FROM dbo.INSPEC_M_ParkingMap WITH (UPDLOCK,HOLDLOCK)
                            WHERE CompanyID=@c AND LocationID=@l AND MapID=@id AND IsCurrentVersion=1", _mainConnection, tx))
                        {
                            cmd.Parameters.AddRange(new[] { P("@c", SqlDbType.VarChar, company), P("@l", SqlDbType.VarChar, location), P("@id", SqlDbType.Int, mapID) });
                            using (SqlDataReader rd = cmd.ExecuteReader())
                            {
                                if (!rd.Read()) throw new InvalidOperationException("Parking map tidak CURRENT atau scope salah.");
                                oldX = D(rd[0]); oldY = D(rd[1]); oldW = D(rd[2]); oldH = D(rd[3]); version = Convert.ToInt32(rd[4]);
                            }
                        }
                        if (version <= 1) throw new InvalidOperationException("Clone sebagai New Version sebelum migrasi geometry.");
                        if (oldW <= 0 || oldH <= 0) throw new InvalidOperationException("ViewBox lama invalid.");
                        if (mode == "EXTEND_BOTTOM" && (oldX != 0 || oldY != 0 || oldW != newWidth || newHeight <= oldH))
                            throw new InvalidOperationException("EXTEND_BOTTOM wajib origin (0,0), lebar sama, dan tinggi bertambah.");
                        decimal sx = mode == "EXTEND_BOTTOM" ? 1M : (mode == "AUTO_ALIGN" ? autoSx : newWidth / oldW);
                        decimal sy = mode == "EXTEND_BOTTOM" ? 1M : (mode == "AUTO_ALIGN" ? autoSy : newHeight / oldH);
                        decimal dx = mode == "AUTO_ALIGN" ? autoDx : 0M;
                        decimal dy = mode == "AUTO_ALIGN" ? autoDy : 0M;
                        if (sx <= 0 || sy <= 0 || sx > 10M || sy > 10M ||
                            Math.Abs(dx) > newWidth * .18M || Math.Abs(dy) > newHeight * .18M)
                            throw new InvalidOperationException("Parameter transform tidak aman.");
                        // Determine the known physical PK name; never accept arbitrary identifiers from the request.
                        int physicalKey = Convert.ToInt32(Scalar(_mainConnection, tx,
                            "SELECT CASE WHEN COL_LENGTH('dbo.INSPEC_M_ParkingMapElement','ElementID') IS NOT NULL THEN 1 WHEN COL_LENGTH('dbo.INSPEC_M_ParkingMapElement','SvgElementID') IS NOT NULL THEN 2 WHEN COL_LENGTH('dbo.INSPEC_M_ParkingMapElement','MapPathID') IS NOT NULL THEN 3 ELSE 0 END"));
                        if (physicalKey == 0) throw new InvalidOperationException("Physical key ParkingMapElement tidak ditemukan.");
                        string key = physicalKey == 1 ? "ElementID" : (physicalKey == 2 ? "SvgElementID" : "MapPathID");
                        var shapes = new List<Shape>();
                        string selectSql = "SELECT " + key + ",ShapeType,SvgPathData,ShapeAttributes FROM dbo.INSPEC_M_ParkingMapElement WITH (UPDLOCK,HOLDLOCK) WHERE MapID=@id";
                        using (var cmd = new SqlCommand(selectSql, _mainConnection, tx))
                        {
                            cmd.Parameters.Add(P("@id", SqlDbType.Int, mapID));
                            using (SqlDataReader rd = cmd.ExecuteReader())
                                while (rd.Read()) shapes.Add(new Shape { Id = Convert.ToInt32(rd[0]), Kind = Convert.ToString(rd[1]), Svg = rd.IsDBNull(2) ? null : Convert.ToString(rd[2]), Attributes = rd.IsDBNull(3) ? null : Convert.ToString(rd[3]) });
                        }
                        foreach (Shape s in shapes)
                        {
                            string svg = s.Svg, attr = s.Attributes;
                            if (mode == "SCALE_XY" || mode == "AUTO_ALIGN")
                            {
                                if (String.Equals(s.Kind, "PATH", StringComparison.OrdinalIgnoreCase)) svg = TransformPath(svg, oldX, oldY, sx, sy, dx, dy);
                                else if (String.Equals(s.Kind, "CIRCLE", StringComparison.OrdinalIgnoreCase)) attr = TransformCircle(attr, oldX, oldY, sx, sy, dx, dy);
                                else throw new InvalidOperationException("Geometry kind unsupported: " + s.Kind + ". Tidak ada update parsial.");
                            }
                            if (mode == "SCALE_XY" || mode == "AUTO_ALIGN")
                            {
                                string updateSql = "UPDATE dbo.INSPEC_M_ParkingMapElement SET SvgPathData=@svg,ShapeAttributes=@attr WHERE " + key + "=@eid AND MapID=@id";
                                if (Execute(_mainConnection, tx, updateSql,
                                    P("@svg", SqlDbType.NVarChar, svg), P("@attr", SqlDbType.NVarChar, attr),
                                    P("@eid", SqlDbType.Int, s.Id), P("@id", SqlDbType.Int, mapID)) != 1)
                                    throw new InvalidOperationException("Concurrency conflict on polygon ID " + s.Id);
                            }
                        }
                        // Metadata and geometry are committed in the same transaction.
                        int count = Execute(_mainConnection, tx, @"UPDATE dbo.INSPEC_M_ParkingMap SET
                            MapName=@name, Description=@desc, ImagePath=@path, ViewBoxWidth=@w, ViewBoxHeight=@h, IsActive=@active
                            WHERE CompanyID=@c AND LocationID=@l AND MapID=@id AND IsCurrentVersion=1",
                            P("@name", SqlDbType.NVarChar, mapName), P("@desc", SqlDbType.NVarChar, description ?? ""),
                            P("@path", SqlDbType.NVarChar, imagePath), P("@w", SqlDbType.Decimal, newWidth), P("@h", SqlDbType.Decimal, newHeight),
                            P("@active", SqlDbType.Bit, isActive), P("@c", SqlDbType.VarChar, company), P("@l", SqlDbType.VarChar, location), P("@id", SqlDbType.Int, mapID));
                        if (count != 1) throw new InvalidOperationException("Map update conflict, rollback.");
                        tx.Commit(); return shapes.Count;
                    }
                    catch { tx.Rollback(); throw; }
                }
            }
            finally { if (_mainConnection.State == ConnectionState.Open) _mainConnection.Close(); }
        }
    }
}
