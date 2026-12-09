using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.Text;

namespace INSPEC.BRC
{
    // Add as M_LightingMapEditor.cs to the existing BRC project.
    public class M_MapEditor : WAL.BR.BRInteractionBase
    {
        private static void ValidateScope(string companyID, string locationID)
        {
            if (String.IsNullOrWhiteSpace(companyID) || String.IsNullOrWhiteSpace(locationID))
                throw new ArgumentException("CompanyID dan LocationID wajib diisi.");
        }
        private static SqlParameter Varchar(string name, int size, string value)
        {
            return new SqlParameter(name, SqlDbType.VarChar, size) { Value = value };
        }
        private DataSet ExecuteRead(string procedureName, SqlParameter[] parameters)
        {
            DataSet result = new DataSet();
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                using (SqlCommand cmd = new SqlCommand(procedureName, _mainConnection))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.CommandTimeout = 120;
                    cmd.Parameters.AddRange(parameters);
                    using (SqlDataAdapter da = new SqlDataAdapter(cmd)) da.Fill(result);
                }
                return result;
            }
            finally
            {
                if (_mainConnection.State != ConnectionState.Closed) _mainConnection.Close();
            }
        }
        public int CreateParkingMapElement(string companyID, string locationID, int mapID, int slotID,
            string shapeType, string pathData, string attributes, decimal strokeWidth, string changedBy)
        {
            ValidateScope(companyID, locationID);
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                using (SqlCommand cmd = new SqlCommand("dbo.spINSPEC_CreateParkingMapElement", _mainConnection))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.Add(Varchar("@CompanyID", 20, companyID));
                    cmd.Parameters.Add(Varchar("@LocationID", 20, locationID));
                    cmd.Parameters.Add("@MapID", SqlDbType.Int).Value = mapID;
                    cmd.Parameters.Add("@SlotID", SqlDbType.Int).Value = slotID;
                    cmd.Parameters.Add(Varchar("@ShapeType", 20, shapeType));
                    cmd.Parameters.Add("@SvgPathData", SqlDbType.NVarChar, -1).Value = (object)pathData ?? DBNull.Value;
                    cmd.Parameters.Add("@ShapeAttributes", SqlDbType.NVarChar, 2000).Value = (object)attributes ?? DBNull.Value;
                    var width = cmd.Parameters.Add("@StrokeWidth", SqlDbType.Decimal); width.Precision = 10; width.Scale = 3; width.Value = strokeWidth;
                    cmd.Parameters.Add("@ChangedBy", SqlDbType.NVarChar, 200).Value = changedBy;
                    var output = cmd.Parameters.Add("@NewElementID", SqlDbType.Int); output.Direction = ParameterDirection.Output;
                    cmd.ExecuteNonQuery();
                    return Convert.ToInt32(output.Value);
                }
            }
            finally { if (_mainConnection.State != ConnectionState.Closed) _mainConnection.Close(); }
        }
        public void SaveParkingMapElement(string companyID, string locationID, int mapID, int elementID, string actionType, string changedBy)
        {
            ValidateScope(companyID, locationID);
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                using (SqlCommand cmd = new SqlCommand("dbo.spINSPEC_SaveParkingMapElement", _mainConnection))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.Add(Varchar("@CompanyID", 20, companyID));
                    cmd.Parameters.Add(Varchar("@LocationID", 20, locationID));
                    cmd.Parameters.Add("@MapID", SqlDbType.Int).Value = mapID;
                    cmd.Parameters.Add("@ElementID", SqlDbType.Int).Value = elementID;
                    cmd.Parameters.Add(Varchar("@ActionType", 20, actionType));
                    cmd.Parameters.Add("@ChangedBy", SqlDbType.NVarChar, 200).Value = changedBy;
                    cmd.ExecuteNonQuery();
                }
            }
            finally { if (_mainConnection.State != ConnectionState.Closed) _mainConnection.Close(); }
        }
        public void RemapParkingMapElement(string companyID, string locationID, int mapID,
            int elementID, int targetSlotID, string changedBy)
        {
            ValidateScope(companyID, locationID);
            if (mapID <= 0 || elementID <= 0 || targetSlotID <= 0 || String.IsNullOrWhiteSpace(changedBy))
                throw new ArgumentException("Parameter remap tidak valid.");
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                using (SqlCommand cmd = new SqlCommand("dbo.spINSPEC_RemapParkingMapElement", _mainConnection))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.Add(Varchar("@CompanyID", 20, companyID));
                    cmd.Parameters.Add(Varchar("@LocationID", 20, locationID));
                    cmd.Parameters.Add("@MapID", SqlDbType.Int).Value = mapID;
                    cmd.Parameters.Add("@ElementID", SqlDbType.Int).Value = elementID;
                    cmd.Parameters.Add("@TargetSlotID", SqlDbType.Int).Value = targetSlotID;
                    cmd.Parameters.Add("@ChangedBy", SqlDbType.NVarChar, 200).Value = changedBy;
                    cmd.ExecuteNonQuery();
                }
            }
            finally { if (_mainConnection.State != ConnectionState.Closed) _mainConnection.Close(); }
        }

        public void UpdateParkingMapGeometry(string companyID, string locationID, int mapID, int elementID,
            string shapeType, string pathData, string attributes, string changedBy)
        {
            ValidateScope(companyID, locationID);
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                using (SqlCommand cmd = new SqlCommand("dbo.spINSPEC_UpdateParkingMapGeometry", _mainConnection))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.Add(Varchar("@CompanyID", 20, companyID));
                    cmd.Parameters.Add(Varchar("@LocationID", 20, locationID));
                    cmd.Parameters.Add("@MapID", SqlDbType.Int).Value = mapID;
                    cmd.Parameters.Add("@ElementID", SqlDbType.Int).Value = elementID;
                    cmd.Parameters.Add(Varchar("@ShapeType", 20, shapeType));
                    cmd.Parameters.Add("@SvgPathData", SqlDbType.NVarChar, -1).Value = (object)pathData ?? DBNull.Value;
                    cmd.Parameters.Add("@ShapeAttributes", SqlDbType.NVarChar, 2000).Value = (object)attributes ?? DBNull.Value;
                    cmd.Parameters.Add("@ChangedBy", SqlDbType.NVarChar, 200).Value = changedBy;
                    cmd.ExecuteNonQuery();
                }
            }
            finally { if (_mainConnection.State != ConnectionState.Closed) _mainConnection.Close(); }
        }
        public DataSet GetParkingMapEditor(string companyID, string locationID)
        {
            ValidateScope(companyID, locationID);
            return ExecuteRead("dbo.spINSPEC_GetParkingMapEditor", new SqlParameter[]
            {
                Varchar("@CompanyID", 20, companyID),
                Varchar("@LocationID", 20, locationID)
            });
        }

        public int CreateParkingZone(string companyID, string locationID, int mapID,
            string zoneCode, string zoneName, string createdBy)
        {
            ValidateScope(companyID, locationID);
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                using (SqlCommand cmd = new SqlCommand("dbo.spINSPEC_CreateParkingZone", _mainConnection))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.Add(Varchar("@CompanyID", 20, companyID));
                    cmd.Parameters.Add(Varchar("@LocationID", 20, locationID));
                    cmd.Parameters.Add("@MapID", SqlDbType.Int).Value = mapID;
                    cmd.Parameters.Add(Varchar("@ZoneCode", 30, zoneCode));
                    cmd.Parameters.Add("@ZoneName", SqlDbType.NVarChar, 200).Value = zoneName;
                    cmd.Parameters.Add("@CreatedBy", SqlDbType.NVarChar, 200).Value = createdBy;
                    SqlParameter output = cmd.Parameters.Add("@NewZoneID", SqlDbType.Int);
                    output.Direction = ParameterDirection.Output;
                    cmd.ExecuteNonQuery();
                    return Convert.ToInt32(output.Value);
                }
            }
            finally { if (_mainConnection.State != ConnectionState.Closed) _mainConnection.Close(); }
        }
        public int CreateParkingSlot(string companyID, string locationID, int mapID,
            int zoneID, string slotCode, string slotName, string slotType)
        {
            ValidateScope(companyID, locationID);
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                using (SqlCommand cmd = new SqlCommand("dbo.spINSPEC_CreateParkingSlot", _mainConnection))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.Add(Varchar("@CompanyID", 20, companyID));
                    cmd.Parameters.Add(Varchar("@LocationID", 20, locationID));
                    cmd.Parameters.Add("@MapID", SqlDbType.Int).Value = mapID;
                    cmd.Parameters.Add("@ZoneID", SqlDbType.Int).Value = zoneID > 0 ? (object)zoneID : DBNull.Value;
                    cmd.Parameters.Add(Varchar("@SlotCode", 50, slotCode));
                    cmd.Parameters.Add("@SlotName", SqlDbType.NVarChar, 200).Value =
                        String.IsNullOrWhiteSpace(slotName) ? (object)DBNull.Value : slotName;
                    cmd.Parameters.Add(Varchar("@SlotType", 30, slotType));
                    SqlParameter output = cmd.Parameters.Add("@NewSlotID", SqlDbType.Int);
                    output.Direction = ParameterDirection.Output;
                    cmd.ExecuteNonQuery();
                    return Convert.ToInt32(output.Value);
                }
            }
            finally { if (_mainConnection.State != ConnectionState.Closed) _mainConnection.Close(); }
        }
        public int CreateParkingMap(string companyID, string locationID, string mapCode,
            string mapName, string floorCode, string imagePath, decimal viewBoxWidth,
            decimal viewBoxHeight, string description, string createdBy)
        {
            ValidateScope(companyID, locationID);
            if (String.IsNullOrWhiteSpace(floorCode) || String.IsNullOrWhiteSpace(createdBy))
                throw new ArgumentException("FloorCode dan CreatedBy wajib diisi.");
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                using (SqlCommand cmd = new SqlCommand("dbo.spINSPEC_CreateParkingMap", _mainConnection))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.CommandTimeout = 120;
                    cmd.Parameters.Add(Varchar("@CompanyID", 20, companyID));
                    cmd.Parameters.Add(Varchar("@LocationID", 20, locationID));
                    cmd.Parameters.Add(Varchar("@MapCode", 30, mapCode));
                    cmd.Parameters.Add("@MapName", SqlDbType.NVarChar, 300).Value = mapName;
                    cmd.Parameters.Add(Varchar("@FloorCode", 30, floorCode));
                    cmd.Parameters.Add("@ImagePath", SqlDbType.NVarChar, 1000).Value = imagePath;
                    var w = cmd.Parameters.Add("@ViewBoxWidth", SqlDbType.Decimal); w.Precision = 18; w.Scale = 4; w.Value = viewBoxWidth;
                    var h = cmd.Parameters.Add("@ViewBoxHeight", SqlDbType.Decimal); h.Precision = 18; h.Scale = 4; h.Value = viewBoxHeight;
                    cmd.Parameters.Add("@Description", SqlDbType.NVarChar, 1000).Value = String.IsNullOrWhiteSpace(description) ? (object)DBNull.Value : description;
                    cmd.Parameters.Add("@CreatedBy", SqlDbType.NVarChar, 200).Value = createdBy;
                    var output = cmd.Parameters.Add("@NewMapID", SqlDbType.Int); output.Direction = ParameterDirection.Output;
                    cmd.ExecuteNonQuery();
                    if (output.Value == null || output.Value == DBNull.Value) throw new InvalidOperationException("NewMapID kosong.");
                    return Convert.ToInt32(output.Value);
                }
            }
            finally { if (_mainConnection.State != ConnectionState.Closed) _mainConnection.Close(); }
        }

        // Parking map versioning; @NewMapID is an OUTPUT parameter.
        public int CloneParkingMapVersion(string companyID, string locationID,
            int sourceMapID, string createdBy)
        {
            ValidateScope(companyID, locationID);
            if (sourceMapID <= 0 || String.IsNullOrWhiteSpace(createdBy))
                throw new ArgumentException("SourceMapID atau CreatedBy tidak valid.");
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                using (SqlCommand cmd = new SqlCommand("dbo.spINSPEC_CloneParkingMapVersion", _mainConnection))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.CommandTimeout = 120;
                    cmd.Parameters.Add(Varchar("@CompanyID", 20, companyID));
                    cmd.Parameters.Add(Varchar("@LocationID", 20, locationID));
                    cmd.Parameters.Add("@SourceMapID", SqlDbType.Int).Value = sourceMapID;
                    cmd.Parameters.Add("@CreatedBy", SqlDbType.NVarChar, 200).Value = createdBy;
                    SqlParameter output = cmd.Parameters.Add("@NewMapID", SqlDbType.Int);
                    output.Direction = ParameterDirection.Output;
                    cmd.ExecuteNonQuery();
                    if (output.Value == null || output.Value == DBNull.Value)
                        throw new InvalidOperationException("SP CloneParkingMapVersion tidak mengembalikan NewMapID.");
                    return Convert.ToInt32(output.Value);
                }
            }
            finally { if (_mainConnection.State != ConnectionState.Closed) _mainConnection.Close(); }
        }

        // Parameter order matches M_LightingMapEditor.aspx.cs and the SQL procedure.
        public void UpdateParkingMap(string companyID, string locationID, int mapID,
            string mapName, string description, string imagePath,
            decimal? viewBoxWidth, decimal? viewBoxHeight, bool isActive, string updatedBy)
        {
            ValidateScope(companyID, locationID);
            if (mapID <= 0 || String.IsNullOrWhiteSpace(mapName) || String.IsNullOrWhiteSpace(updatedBy))
                throw new ArgumentException("MapID, MapName dan UpdatedBy wajib valid.");
            if (viewBoxWidth.HasValue != viewBoxHeight.HasValue)
                throw new ArgumentException("ViewBoxWidth dan ViewBoxHeight harus diisi bersama.");
            if (viewBoxWidth.HasValue && (viewBoxWidth.Value <= 0 || viewBoxHeight.Value <= 0))
                throw new ArgumentException("Ukuran ViewBox harus positif.");
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                using (SqlCommand cmd = new SqlCommand("dbo.spINSPEC_UpdateParkingMap", _mainConnection))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.CommandTimeout = 120;
                    cmd.Parameters.Add(Varchar("@CompanyID", 20, companyID));
                    cmd.Parameters.Add(Varchar("@LocationID", 20, locationID));
                    cmd.Parameters.Add("@MapID", SqlDbType.Int).Value = mapID;
                    cmd.Parameters.Add("@MapName", SqlDbType.NVarChar, 300).Value = mapName.Trim();
                    cmd.Parameters.Add("@Description", SqlDbType.NVarChar, 1000).Value =
                        String.IsNullOrWhiteSpace(description) ? (object)DBNull.Value : description;
                    cmd.Parameters.Add("@ImagePath", SqlDbType.NVarChar, 1000).Value =
                        String.IsNullOrWhiteSpace(imagePath) ? (object)DBNull.Value : imagePath;
                    cmd.Parameters.Add("@IsActive", SqlDbType.Bit).Value = isActive;
                    cmd.Parameters.Add("@UpdatedBy", SqlDbType.NVarChar, 200).Value = updatedBy;
                    SqlParameter width = cmd.Parameters.Add("@ViewBoxWidth", SqlDbType.Decimal);
                    width.Precision = 18; width.Scale = 4;
                    width.Value = viewBoxWidth.HasValue ? (object)viewBoxWidth.Value : DBNull.Value;
                    SqlParameter height = cmd.Parameters.Add("@ViewBoxHeight", SqlDbType.Decimal);
                    height.Precision = 18; height.Scale = 4;
                    height.Value = viewBoxHeight.HasValue ? (object)viewBoxHeight.Value : DBNull.Value;
                    cmd.ExecuteNonQuery();
                }
            }
            finally { if (_mainConnection.State != ConnectionState.Closed) _mainConnection.Close(); }
        }

        public DataSet GetLightingMapEditor(string companyID, string locationID)
        {
            ValidateScope(companyID, locationID);
            DataSet ds = ExecuteRead("spINSPEC_GetLightingMapEditor", new SqlParameter[]
            {
                Varchar("@CompanyID", 20, companyID),
                Varchar("@LocationID", 20, locationID)
            });

            // Ambil status Current langsung dari master sebagai sumber otoritatif.
            // SP editor lama mungkin belum mengembalikan IsCurrentVersion.
            if (ds.Tables.Count == 0 || !ds.Tables[0].Columns.Contains("MapID"))
                throw new InvalidOperationException("Result set master map tidak memiliki MapID.");

            DataTable mapTable = ds.Tables[0];
            if (!mapTable.Columns.Contains("IsCurrentVersion"))
                mapTable.Columns.Add("IsCurrentVersion", typeof(bool));

            Dictionary<int, bool> statuses = new Dictionary<int, bool>();
            try
            {
                if (_mainConnection.State != ConnectionState.Open)
                    _mainConnection.Open();
                using (SqlCommand cmd = new SqlCommand(
                    @"SELECT MapID, IsCurrentVersion
                      FROM dbo.INSPEC_M_LightingMap
                      WHERE CompanyID = @CompanyID AND LocationID = @LocationID", _mainConnection))
                {
                    cmd.Parameters.Add(Varchar("@CompanyID", 20, companyID));
                    cmd.Parameters.Add(Varchar("@LocationID", 20, locationID));
                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                            statuses.Add(reader.GetInt32(0), reader.GetBoolean(1));
                    }
                }
            }
            finally
            {
                if (_mainConnection.State != ConnectionState.Closed)
                    _mainConnection.Close();
            }
            foreach (DataRow row in mapTable.Rows)
            {
                int id = Convert.ToInt32(row["MapID"]);
                bool isCurrent;
                if (!statuses.TryGetValue(id, out isCurrent))
                    throw new InvalidOperationException("MapID tidak ditemukan pada scope master map: " + id);
                row["IsCurrentVersion"] = isCurrent;
            }
            return ds;
        }
        public void SaveLightingMapEditor(string companyID, string locationID,
            int mapID, int mapPathID, string actionType, string changedBy, string remarks)
        {
            ValidateScope(companyID, locationID);
            if (actionType != "HIDE" && actionType != "SHOW" &&
                actionType != "DELETE" && actionType != "RESTORE")
                throw new ArgumentException("ActionType tidak valid.");
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                using (SqlCommand cmd = new SqlCommand("spINSPEC_SaveLightingMapEditor", _mainConnection))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.CommandTimeout = 60;
                    cmd.Parameters.Add(Varchar("@CompanyID", 20, companyID));
                    cmd.Parameters.Add(Varchar("@LocationID", 20, locationID));
                    cmd.Parameters.Add("@MapID", SqlDbType.Int).Value = mapID;
                    cmd.Parameters.Add("@MapPathID", SqlDbType.Int).Value = mapPathID;
                    cmd.Parameters.Add(Varchar("@ActionType", 20, actionType));
                    cmd.Parameters.Add("@ChangedBy", SqlDbType.NVarChar, 100).Value = changedBy;
                    cmd.Parameters.Add("@Remarks", SqlDbType.NVarChar, 500).Value =
                        (object)remarks ?? DBNull.Value;
                    cmd.ExecuteNonQuery();
                }
            }
            finally
            {
                if (_mainConnection.State != ConnectionState.Closed) _mainConnection.Close();
            }
        }

        public DataSet GetLightingMapEditorLights(string companyID, string locationID)
        {
            ValidateScope(companyID, locationID);
            return ExecuteRead("spINSPEC_GetLightingMapEditorLights", new SqlParameter[]
            {
                Varchar("@CompanyID", 20, companyID),
                Varchar("@LocationID", 20, locationID)
            });
        }
        public void CreateLightingMapElement(string companyID, string locationID,
            int mapID, int lightID, string shapeType, string pathData,
            string attributes, decimal strokeWidth, string changedBy)
        {
            ValidateScope(companyID, locationID);
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                using (SqlCommand cmd = new SqlCommand("spINSPEC_CreateLightingMapElement", _mainConnection))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.CommandTimeout = 60;
                    cmd.Parameters.Add(Varchar("@CompanyID", 20, companyID));
                    cmd.Parameters.Add(Varchar("@LocationID", 20, locationID));
                    cmd.Parameters.Add("@MapID", SqlDbType.Int).Value = mapID;
                    cmd.Parameters.Add("@LightID", SqlDbType.Int).Value = lightID;
                    cmd.Parameters.Add(Varchar("@ShapeType", 20, shapeType));
                    cmd.Parameters.Add("@SvgPathData", SqlDbType.NVarChar, -1).Value = (object)pathData ?? DBNull.Value;
                    cmd.Parameters.Add("@ShapeAttributes", SqlDbType.NVarChar, -1).Value = (object)attributes ?? DBNull.Value;
                    cmd.Parameters.Add("@StrokeWidth", SqlDbType.Decimal).Value = strokeWidth;
                    cmd.Parameters.Add("@ChangedBy", SqlDbType.NVarChar, 100).Value = changedBy;
                    cmd.ExecuteNonQuery();
                }
            }
            finally
            {
                if (_mainConnection.State != ConnectionState.Closed) _mainConnection.Close();
            }
        }

        public void UpdateLightingMapGeometry(
    string companyID,
    string locationID,
    int mapID,
    int mapPathID,
    string shapeType,
    string svgPathData,
    string shapeAttributes,
    string changedBy,
    string remarks)
        {
            ValidateScope(companyID, locationID);

            if (shapeType != "CIRCLE" && shapeType != "PATH")
                throw new ArgumentException("ShapeType tidak valid.");

            if (shapeType == "CIRCLE")
            {
                var serializer = new System.Web.Script.Serialization.JavaScriptSerializer();
                var attributes = serializer.Deserialize<Dictionary<string, object>>(
                    shapeAttributes ?? "");

                if (attributes == null ||
                    !attributes.ContainsKey("cx") ||
                    !attributes.ContainsKey("cy") ||
                    !attributes.ContainsKey("r"))
                    throw new ArgumentException("Koordinat marker tidak valid.");

                double cx = Convert.ToDouble(attributes["cx"],
                    System.Globalization.CultureInfo.InvariantCulture);
                double cy = Convert.ToDouble(attributes["cy"],
                    System.Globalization.CultureInfo.InvariantCulture);
                double r = Convert.ToDouble(attributes["r"],
                    System.Globalization.CultureInfo.InvariantCulture);

                if (Double.IsNaN(cx) || Double.IsInfinity(cx) ||
                    Double.IsNaN(cy) || Double.IsInfinity(cy) ||
                    Double.IsNaN(r) || Double.IsInfinity(r) || r <= 0)
                    throw new ArgumentException("Koordinat marker tidak valid.");
            }
            else
            {
                if (String.IsNullOrWhiteSpace(svgPathData) ||
                    svgPathData.Length > 20000)
                    throw new ArgumentException("SVG Path tidak valid.");
            }

            try
            {
                if (_mainConnection.State != ConnectionState.Open)
                    _mainConnection.Open();

                using (SqlCommand cmd = new SqlCommand(
                    "spINSPEC_UpdateLightingMapGeometry", _mainConnection))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.CommandTimeout = 60;

                    cmd.Parameters.Add(Varchar("@CompanyID", 20, companyID));
                    cmd.Parameters.Add(Varchar("@LocationID", 20, locationID));
                    cmd.Parameters.Add("@MapID", SqlDbType.Int).Value = mapID;
                    cmd.Parameters.Add("@MapPathID", SqlDbType.Int).Value = mapPathID;
                    cmd.Parameters.Add("@ShapeType", SqlDbType.VarChar, 20).Value = shapeType;
                    cmd.Parameters.Add("@SvgPathData", SqlDbType.NVarChar, -1).Value =
                        (object)svgPathData ?? DBNull.Value;
                    cmd.Parameters.Add("@ShapeAttributes", SqlDbType.NVarChar, -1).Value =
                        (object)shapeAttributes ?? DBNull.Value;
                    cmd.Parameters.Add("@ChangedBy", SqlDbType.NVarChar, 100).Value = changedBy;
                    cmd.Parameters.Add("@Remarks", SqlDbType.NVarChar, 500).Value =
                        (object)remarks ?? DBNull.Value;

                    cmd.ExecuteNonQuery();
                }
            }
            finally
            {
                if (_mainConnection.State != ConnectionState.Closed)
                    _mainConnection.Close();
            }
        }


        public int CreateLightingMap(
            string companyID,
            string locationID,
            string mapCode,
            string mapName,
            string imagePath,
            decimal viewBoxWidth,
            decimal viewBoxHeight,
            int mapVersion,
            string description,
            string createdBy)
        {
            ValidateScope(companyID, locationID);

            if (string.IsNullOrWhiteSpace(mapCode) ||
                string.IsNullOrWhiteSpace(mapName) ||
                string.IsNullOrWhiteSpace(imagePath) ||
                string.IsNullOrWhiteSpace(createdBy))
            {
                throw new ArgumentException(
                    "Data master lighting map belum lengkap.");
            }

            if (viewBoxWidth <= 0 || viewBoxHeight <= 0)
                throw new ArgumentException("Ukuran ViewBox tidak valid.");

            if (mapVersion < 1)
                throw new ArgumentException("MapVersion minimal 1.");

            try
            {
                if (_mainConnection.State != ConnectionState.Open)
                    _mainConnection.Open();

                using (SqlCommand cmd = new SqlCommand(
                    "dbo.spINSPEC_CreateLightingMap", _mainConnection))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.CommandTimeout = 120;

                    cmd.Parameters.Add(
                        Varchar("@CompanyID", 20, companyID.Trim()));

                    cmd.Parameters.Add(
                        Varchar("@LocationID", 20, locationID.Trim()));

                    cmd.Parameters.Add(
                        Varchar("@MapCode", 30, mapCode.Trim().ToUpperInvariant()));

                    cmd.Parameters.Add("@MapName", SqlDbType.NVarChar, 300)
                        .Value = mapName.Trim();

                    cmd.Parameters.Add("@ImagePath", SqlDbType.NVarChar, 1000)
                        .Value = imagePath.Trim();

                    cmd.Parameters.Add("@ViewBoxX", SqlDbType.Decimal).Value = 0m;
                    cmd.Parameters["@ViewBoxX"].Precision = 18;
                    cmd.Parameters["@ViewBoxX"].Scale = 4;

                    cmd.Parameters.Add("@ViewBoxY", SqlDbType.Decimal).Value = 0m;
                    cmd.Parameters["@ViewBoxY"].Precision = 18;
                    cmd.Parameters["@ViewBoxY"].Scale = 4;

                    SqlParameter width = cmd.Parameters.Add(
                        "@ViewBoxWidth", SqlDbType.Decimal);
                    width.Precision = 18;
                    width.Scale = 4;
                    width.Value = viewBoxWidth;

                    SqlParameter height = cmd.Parameters.Add(
                        "@ViewBoxHeight", SqlDbType.Decimal);
                    height.Precision = 18;
                    height.Scale = 4;
                    height.Value = viewBoxHeight;

                    cmd.Parameters.Add("@MapVersion", SqlDbType.Int)
                        .Value = mapVersion;

                    cmd.Parameters.Add("@Description", SqlDbType.NVarChar, 1000)
                        .Value = string.IsNullOrWhiteSpace(description)
                            ? (object)DBNull.Value
                            : description.Trim();

                    cmd.Parameters.Add("@CreatedBy", SqlDbType.NVarChar, 200)
                        .Value = createdBy.Trim();

                    SqlParameter newMapID = cmd.Parameters.Add(
                        "@NewMapID", SqlDbType.Int);
                    newMapID.Direction = ParameterDirection.Output;

                    // SP menghasilkan SELECT dan parameter OUTPUT.
                    // ExecuteNonQuery tetap membaca parameter OUTPUT.
                    cmd.ExecuteNonQuery();

                    if (newMapID.Value == null ||
                        newMapID.Value == DBNull.Value)
                    {
                        throw new InvalidOperationException(
                            "Stored procedure tidak mengembalikan MapID.");
                    }

                    int mapID = Convert.ToInt32(newMapID.Value);

                    if (mapID <= 0)
                        throw new InvalidOperationException(
                            "MapID hasil penyimpanan tidak valid.");

                    return mapID;
                }
            }
            finally
            {
                if (_mainConnection.State != ConnectionState.Closed)
                    _mainConnection.Close();
            }
        }


        public void UpdateLightingMap(
            string companyID,
            string locationID,
            int mapID,
            string mapName,
            string description,
            string imagePath,
            decimal? viewBoxWidth,
            decimal? viewBoxHeight,
            bool isActive,
            string updatedBy)
        {
            ValidateScope(companyID, locationID);

            if (mapID <= 0)
                throw new ArgumentException("MapID tidak valid.");

            if (string.IsNullOrWhiteSpace(mapName) ||
                mapName.Trim().Length > 300)
                throw new ArgumentException("Map Name wajib diisi (maks. 300 karakter).");

            if (description != null && description.Length > 1000)
                throw new ArgumentException("Description maksimal 1000 karakter.");

            if (string.IsNullOrWhiteSpace(updatedBy) ||
                updatedBy.Trim().Length > 200)
                throw new ArgumentException("UpdatedBy tidak valid.");

            if (viewBoxWidth.HasValue != viewBoxHeight.HasValue)
                throw new ArgumentException(
                    "ViewBoxWidth dan ViewBoxHeight harus diisi bersama.");

            if (viewBoxWidth.HasValue &&
                (viewBoxWidth.Value <= 0 || viewBoxHeight.Value <= 0))
                throw new ArgumentException("ViewBox harus lebih dari nol.");

            using (SqlCommand cmd = new SqlCommand(
                "dbo.spINSPEC_UpdateLightingMap", _mainConnection))
            {
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.CommandTimeout = 60;

                cmd.Parameters.Add("@CompanyID", SqlDbType.VarChar, 20).Value =
                    companyID.Trim();

                cmd.Parameters.Add("@LocationID", SqlDbType.VarChar, 20).Value =
                    locationID.Trim();

                cmd.Parameters.Add("@MapID", SqlDbType.Int).Value = mapID;

                cmd.Parameters.Add("@MapName", SqlDbType.NVarChar, 300).Value =
                    mapName.Trim();

                cmd.Parameters.Add("@Description", SqlDbType.NVarChar, 1000).Value =
                    description == null ? (object)DBNull.Value : description.Trim();

                cmd.Parameters.Add("@ImagePath", SqlDbType.NVarChar, 1000).Value =
                    string.IsNullOrWhiteSpace(imagePath)
                        ? (object)DBNull.Value
                        : imagePath.Trim();

                SqlParameter widthParam =
                    cmd.Parameters.Add("@ViewBoxWidth", SqlDbType.Decimal);
                widthParam.Precision = 18;
                widthParam.Scale = 4;
                widthParam.Value = viewBoxWidth.HasValue
                    ? (object)viewBoxWidth.Value
                    : DBNull.Value;

                SqlParameter heightParam =
                    cmd.Parameters.Add("@ViewBoxHeight", SqlDbType.Decimal);
                heightParam.Precision = 18;
                heightParam.Scale = 4;
                heightParam.Value = viewBoxHeight.HasValue
                    ? (object)viewBoxHeight.Value
                    : DBNull.Value;

                cmd.Parameters.Add("@IsActive", SqlDbType.Bit).Value = isActive;

                cmd.Parameters.Add("@UpdatedBy", SqlDbType.NVarChar, 200).Value =
                    updatedBy.Trim();

                try
                {
                    if (_mainConnection.State != ConnectionState.Open)
                        _mainConnection.Open();

                    cmd.ExecuteNonQuery();
                }
                finally
                {
                    if (_mainConnection.State == ConnectionState.Open)
                        _mainConnection.Close();
                }
            }
        }

        public DataSet CloneLightingMapVersion(string companyID, string locationID,
            int sourceMapID, string createdBy)
        {
            ValidateScope(companyID, locationID);
            if (sourceMapID <= 0 || String.IsNullOrWhiteSpace(createdBy) || createdBy.Length > 200)
                throw new ArgumentException("Parameter cloning tidak valid.");
            return ExecuteRead("dbo.spINSPEC_CloneLightingMapVersion", new SqlParameter[]
            {
                Varchar("@CompanyID", 20, companyID),
                Varchar("@LocationID", 20, locationID),
                new SqlParameter("@SourceMapID", SqlDbType.Int) { Value = sourceMapID },
                new SqlParameter("@CreatedBy", SqlDbType.NVarChar, 200) { Value = createdBy.Trim() }
            });
        }

        // MAP-01D-2B2F: atomic upsert, never overwrite an existing special allocation.
        public int ImportParkingJson(
            string companyID,
            string locationID,
            int mapID,
            string floorCode,
            int sourceWidth,
            int sourceHeight,
            System.Collections.Generic.List<ParkingImportSlot> slots,
            string changedBy)
        {
            ValidateScope(companyID, locationID);
            floorCode = (floorCode ?? "").Trim().ToUpperInvariant();

            if (floorCode != "B1"
                && floorCode != "B2"
                && floorCode != "B3"
                && floorCode != "MOTOR")
            {
                throw new ArgumentException(
                    "FloorCode import tidak didukung.");
            }

            if (mapID <= 0 || sourceWidth <= 0 || sourceHeight <= 0)
            {
                throw new ArgumentException(
                    "MapID atau dimensi sumber tidak valid.");
            }
            if (slots == null || slots.Count == 0 || slots.Count > 3000) throw new ArgumentException("Jumlah slot tidak valid.");
            if (String.IsNullOrWhiteSpace(changedBy)) changedBy = "INSPEC";
            if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
            try
            {
                using (SqlTransaction tx = _mainConnection.BeginTransaction(IsolationLevel.Serializable))
                {
                    try
                    {
                        decimal width, height, originX, originY;
                        string floor;
                        using (SqlCommand cmd = new SqlCommand(@"SELECT FloorCode,ViewBoxX,ViewBoxY,ViewBoxWidth,ViewBoxHeight
                          FROM dbo.INSPEC_M_ParkingMap WITH(UPDLOCK,HOLDLOCK)
                          WHERE CompanyID=@C AND LocationID=@L AND MapID=@M AND IsActive=1 AND IsCurrentVersion=1", _mainConnection, tx))
                        {
                            cmd.Parameters.AddWithValue("@C", companyID); cmd.Parameters.AddWithValue("@L", locationID);
                            cmd.Parameters.AddWithValue("@M", mapID);
                            using (SqlDataReader r = cmd.ExecuteReader())
                            {
                                if (!r.Read()) throw new InvalidOperationException("Map aktif/current tidak ditemukan.");
                                floor = Convert.ToString(r[0]); originX = Convert.ToDecimal(r[1]); originY = Convert.ToDecimal(r[2]);
                                width = Convert.ToDecimal(r[3]); height = Convert.ToDecimal(r[4]);
                            }
                        }
                        if (!String.Equals(
                            (floor ?? "").Trim(),
                            floorCode,
                            StringComparison.OrdinalIgnoreCase))
                        {
                            throw new InvalidOperationException(
                                "FloorCode JSON (" + floorCode
                                + ") tidak sesuai dengan FloorCode map ("
                                + floor + "). Import dibatalkan.");
                        }
                        // Accept resolution differences only when the aspect ratio is nearly identical.
                        // A crop or different floor plan must never be silently stretched into place.
                        if (originX != 0 || originY != 0 || width <= 0 || height <= 0)
                            throw new InvalidOperationException("ViewBox map tidak didukung untuk import.");
                        bool scalePaths = width != sourceWidth || height != sourceHeight;
                        if (scalePaths)
                        {
                            double sourceRatio = (double)sourceWidth / sourceHeight;
                            double targetRatio = (double)width / (double)height;
                            if (Math.Abs(targetRatio / sourceRatio - 1.0) > 0.01)
                                throw new InvalidOperationException(
                                    "Rasio gambar JSON dan ViewBox berbeda lebih dari 1%. " +
                                    "Import otomatis dibatalkan untuk mencegah polygon bergeser.");
                        }
                        foreach (ParkingImportSlot slot in slots)
                        {
                            // Do not mutate caller data. Re-importing the same JSON must not rescale twice.
                            string importPath = scalePaths
                                ? ScaleParkingImportPath(slot.Path,
                                    (double)width / sourceWidth,
                                    (double)height / sourceHeight)
                                : slot.Path;
                            int slotID = 0;
                            using (SqlCommand cmd = new SqlCommand(@"SELECT SlotID FROM dbo.INSPEC_M_ParkingSlot WITH(UPDLOCK,HOLDLOCK)
                              WHERE CompanyID=@C AND LocationID=@L AND MapID=@M AND SlotCode=@S", _mainConnection, tx))
                            {
                                cmd.Parameters.AddWithValue("@C", companyID); cmd.Parameters.AddWithValue("@L", locationID);
                                cmd.Parameters.AddWithValue("@M", mapID); cmd.Parameters.AddWithValue("@S", slot.Code);
                                object existing = cmd.ExecuteScalar(); if (existing != null) slotID = Convert.ToInt32(existing);
                            }
                            if (slotID == 0)
                                using (SqlCommand cmd = new SqlCommand(
                                    @"INSERT dbo.INSPEC_M_ParkingSlot
                                  (CompanyID, LocationID, MapID, ZoneID,
                                   SlotCode, SlotName, SlotType, IsActive)
                                  VALUES
                                  (@C, @L, @M, NULL,
                                   @S, @N, @T, 1);

                                  SELECT CONVERT(INT, SCOPE_IDENTITY());",
                                    _mainConnection, tx))
                                {
                                    cmd.Parameters.AddWithValue("@C", companyID);
                                    cmd.Parameters.AddWithValue("@L", locationID);
                                    cmd.Parameters.AddWithValue("@M", mapID);
                                    cmd.Parameters.AddWithValue("@S", slot.Code);
                                    cmd.Parameters.AddWithValue("@N", slot.Code);

                                    cmd.Parameters.Add("@T", SqlDbType.VarChar, 30).Value =
                                        floorCode == "MOTOR" ? "MOTORCYCLE" : "STANDARD";

                                    slotID = Convert.ToInt32(cmd.ExecuteScalar());
                                }
                            // Preserve existing EMLI / EMCI / other special allocations; GENERAL never overrides them.
                            using (SqlCommand cmd = new SqlCommand(@"UPDATE dbo.INSPEC_M_ParkingSlot SET
                              AllocationCode=CASE WHEN AllocationCode IS NULL OR AllocationCode IN ('','UNASSIGNED','GENERAL')
                                THEN @A ELSE AllocationCode END WHERE CompanyID=@C AND LocationID=@L AND MapID=@M AND SlotID=@ID", _mainConnection, tx))
                            {
                                cmd.Parameters.AddWithValue("@A", slot.Allocation);
                                cmd.Parameters.AddWithValue("@C", companyID); cmd.Parameters.AddWithValue("@L", locationID);
                                cmd.Parameters.AddWithValue("@M", mapID); cmd.Parameters.AddWithValue("@ID", slotID);
                                cmd.ExecuteNonQuery();
                            }
                            string elementCode = "BULK-" + slot.Code;
                            int elementID = 0;
                            using (SqlCommand cmd = new SqlCommand(@"SELECT ElementID FROM dbo.INSPEC_M_ParkingMapElement WITH(UPDLOCK,HOLDLOCK)
                              WHERE CompanyID=@C AND LocationID=@L AND MapID=@M AND ElementCode=@E", _mainConnection, tx))
                            {
                                cmd.Parameters.AddWithValue("@C", companyID); cmd.Parameters.AddWithValue("@L", locationID);
                                cmd.Parameters.AddWithValue("@M", mapID); cmd.Parameters.AddWithValue("@E", elementCode);
                                object v = cmd.ExecuteScalar(); if (v != null) elementID = Convert.ToInt32(v);
                            }
                            if (elementID == 0)
                            {
                                // Stop rather than create a second geometry for a manually mapped slot.
                                using (SqlCommand cmd = new SqlCommand(@"SELECT COUNT(*) FROM dbo.INSPEC_M_ParkingMapElement
                                  WHERE CompanyID=@C AND LocationID=@L AND MapID=@M AND SlotID=@ID AND IsDeleted=0", _mainConnection, tx))
                                {
                                    cmd.Parameters.AddWithValue("@C", companyID); cmd.Parameters.AddWithValue("@L", locationID);
                                    cmd.Parameters.AddWithValue("@M", mapID); cmd.Parameters.AddWithValue("@ID", slotID);
                                    if (Convert.ToInt32(cmd.ExecuteScalar()) > 0) throw new InvalidOperationException("Slot " + slot.Code + " sudah punya geometry manual; import dibatalkan.");
                                }
                                using (SqlCommand cmd = new SqlCommand(@"INSERT dbo.INSPEC_M_ParkingMapElement
                                  (CompanyID,LocationID,MapID,SlotID,ElementCode,ShapeType,SvgPathData,StrokeWidth,CreatedBy)
                                  VALUES(@C,@L,@M,@ID,@E,'PATH',@P,2,@U)", _mainConnection, tx))
                                {
                                    cmd.Parameters.AddWithValue("@C", companyID); cmd.Parameters.AddWithValue("@L", locationID);
                                    cmd.Parameters.AddWithValue("@M", mapID); cmd.Parameters.AddWithValue("@ID", slotID);
                                    cmd.Parameters.AddWithValue("@E", elementCode); cmd.Parameters.AddWithValue("@P", importPath);
                                    cmd.Parameters.AddWithValue("@U", changedBy); cmd.ExecuteNonQuery();
                                }
                            }
                            else
                            {
                                using (SqlCommand cmd = new SqlCommand(@"UPDATE dbo.INSPEC_M_ParkingMapElement SET SlotID=@ID,
                                  SvgPathData=@P,ShapeType='PATH',IsActive=1,IsVisible=1,IsDeleted=0,
                                  UpdatedBy=@U,UpdatedDate=GETDATE() WHERE CompanyID=@C AND LocationID=@L AND MapID=@M AND ElementID=@E", _mainConnection, tx))
                                {
                                    cmd.Parameters.AddWithValue("@C", companyID); cmd.Parameters.AddWithValue("@L", locationID);
                                    cmd.Parameters.AddWithValue("@M", mapID); cmd.Parameters.AddWithValue("@ID", slotID);
                                    cmd.Parameters.AddWithValue("@E", elementID); cmd.Parameters.AddWithValue("@P", importPath);
                                    cmd.Parameters.AddWithValue("@U", changedBy); cmd.ExecuteNonQuery();
                                }
                            }
                        }
                        tx.Commit(); return slots.Count;
                    }
                    catch { tx.Rollback(); throw; }
                }
            }
            finally { _mainConnection.Close(); }
        }
        public sealed class ParkingImportSlot
        {
            public string Code { get; set; }
            public string Allocation { get; set; }
            public string Path { get; set; }
        }

        // Input is the normalized absolute M/L/Z polygon produced by the server-side
        // JSON validator. Reject other SVG syntax instead of guessing at geometry.
        private static string ScaleParkingImportPath(string source, double scaleX, double scaleY)
        {
            if (String.IsNullOrWhiteSpace(source))
                throw new InvalidOperationException("Polygon kosong.");
            string[] tokens = source.Split(new char[] { ' ', '\t', '\r', '\n' },
                StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length < 10 || tokens[0] != "M" ||
                tokens[tokens.Length - 1] != "Z" ||
                (tokens.Length - 1) % 3 != 0)
                throw new InvalidOperationException("Format polygon tidak mendukung Auto Scale.");

            var output = new StringBuilder();
            for (int i = 0; i < tokens.Length - 1; i += 3)
            {
                if (tokens[i] != (i == 0 ? "M" : "L"))
                    throw new InvalidOperationException("Perintah SVG tidak mendukung Auto Scale.");
                double x, y;
                if (!Double.TryParse(tokens[i + 1], NumberStyles.Float,
                        CultureInfo.InvariantCulture, out x) ||
                    !Double.TryParse(tokens[i + 2], NumberStyles.Float,
                        CultureInfo.InvariantCulture, out y) ||
                    Double.IsNaN(x) || Double.IsNaN(y) ||
                    Double.IsInfinity(x) || Double.IsInfinity(y))
                    throw new InvalidOperationException("Koordinat polygon tidak valid.");
                output.Append(i == 0 ? "M " : " L ");
                output.Append((x * scaleX).ToString("0.####", CultureInfo.InvariantCulture));
                output.Append(" ");
                output.Append((y * scaleY).ToString("0.####", CultureInfo.InvariantCulture));
            }
            output.Append(" Z");
            return output.ToString();
        }
    }
}
