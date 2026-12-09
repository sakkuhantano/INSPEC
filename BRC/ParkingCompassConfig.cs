// INSPEC Parking Compass - scoped to CompanyID + LocationID + FloorCode.
// .NET 4.5 / C# 5 / SQL Server 2012. No Lighting or shared code changes.
using System;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace INSPEC.BRC
{
    public sealed class ParkingCompassConfig : WAL.BR.BRInteractionBase
    {
        public string GetJson(string company, string location)
        {
            var result = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            if (String.IsNullOrWhiteSpace(company) || String.IsNullOrWhiteSpace(location))
                return "{}";                                                                        
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                using (var cmd = new SqlCommand(@"SELECT FloorCode, Enabled, NorthAngle, PosX, PosY
                    FROM dbo.INSPEC_M_ParkingCompass
                    WHERE CompanyID=@c AND LocationID=@l", _mainConnection))
                {
                    cmd.Parameters.Add("@c", SqlDbType.VarChar, 20).Value = company;
                    cmd.Parameters.Add("@l", SqlDbType.VarChar, 20).Value = location;
                    using (var rd = cmd.ExecuteReader())
                        while (rd.Read())
                        {
                            var row = new Dictionary<string, object>();
                            row["Enabled"] = Convert.ToBoolean(rd[1]);
                            row["NorthAngle"] = Convert.ToDouble(rd[2]);
                            row["PosX"] = Convert.ToDouble(rd[3]);
                            row["PosY"] = Convert.ToDouble(rd[4]);
                            result[Convert.ToString(rd[0]).Trim().ToUpperInvariant()] = row;
                        }
                }
            }
            finally { if (_mainConnection.State == ConnectionState.Open) _mainConnection.Close(); }
            return new JavaScriptSerializer().Serialize(result).Replace("<", "\\u003c");
        }
        public void Save(string company, string location, string floor, bool enabled,
            decimal angle, decimal x, decimal y, string actor)
        {
            if (String.IsNullOrWhiteSpace(company) || String.IsNullOrWhiteSpace(location) ||
                String.IsNullOrWhiteSpace(actor) || company.Length > 20 || location.Length > 20 || actor.Length > 200 ||
                (floor != "B1" && floor != "B2" && floor != "B3" && floor != "MOTOR") ||
                angle < -360 || angle > 360 || x < 5 || x > 95 || y < 6 || y > 94)
                throw new ArgumentException("Konfigurasi kompas tidak valid.");
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                using (var tx = _mainConnection.BeginTransaction(IsolationLevel.Serializable))
                {
                    try
                    {
                        using (var cmd = new SqlCommand(@"
                            IF NOT EXISTS(SELECT 1 FROM dbo.INSPEC_M_ParkingMap
                                WHERE CompanyID=@c AND LocationID=@l AND FloorCode=@f AND IsCurrentVersion=1 AND IsActive=1)
                                RAISERROR('Lantai Parking tidak aktif pada scope ini.',16,1);
                            UPDATE dbo.INSPEC_M_ParkingCompass WITH (UPDLOCK, SERIALIZABLE)
                            SET Enabled=@e, NorthAngle=@a, PosX=@x, PosY=@y, UpdatedBy=@u, UpdatedDate=GETDATE()
                            WHERE CompanyID=@c AND LocationID=@l AND FloorCode=@f;
                            IF @@ROWCOUNT=0
                                INSERT dbo.INSPEC_M_ParkingCompass
                                (CompanyID,LocationID,FloorCode,Enabled,NorthAngle,PosX,PosY,UpdatedBy,UpdatedDate)
                                VALUES (@c,@l,@f,@e,@a,@x,@y,@u,GETDATE());", _mainConnection, tx))
                        {
                            cmd.Parameters.Add("@c", SqlDbType.VarChar,20).Value=company;
                            cmd.Parameters.Add("@l", SqlDbType.VarChar,20).Value=location;
                            cmd.Parameters.Add("@f", SqlDbType.VarChar,30).Value=floor;
                            cmd.Parameters.Add("@e", SqlDbType.Bit).Value=enabled;
                            cmd.Parameters.Add("@a", SqlDbType.Decimal).Value=angle;
                            cmd.Parameters["@a"].Precision=8; cmd.Parameters["@a"].Scale=3;
                            cmd.Parameters.Add("@x", SqlDbType.Decimal).Value=x;
                            cmd.Parameters["@x"].Precision=6; cmd.Parameters["@x"].Scale=3;
                            cmd.Parameters.Add("@y", SqlDbType.Decimal).Value=y;
                            cmd.Parameters["@y"].Precision=6; cmd.Parameters["@y"].Scale=3;
                            cmd.Parameters.Add("@u", SqlDbType.VarChar,200).Value=actor;
                            cmd.ExecuteNonQuery();
                        }
                        tx.Commit();
                    }
                    catch { tx.Rollback(); throw; }
                }
            }
            finally { if (_mainConnection.State == ConnectionState.Open) _mainConnection.Close(); }
        }
    }
}
