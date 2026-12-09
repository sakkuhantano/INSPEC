using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

using System.Collections;
using System.Data;
using System.Diagnostics;
using System.Data.SqlClient;
using WAL;

namespace INSPEC.BRC
{
    public class M_DailyLogType : WAL.BR.BRInteractionBase
    {
        #region " Main Functions "
        public bool Insert()
        {
            WAL.BR.CF oCommonFunction = new WAL.BR.CF();
            SqlCommand cmdToExecute = new SqlCommand();
            cmdToExecute.CommandText = "Insert Into Inspec_M_LogType (" +
                                                                        "Code, " +
                                                                        "Name, " +
                                                                        "IsActive, " +
                                                                        "InsertUser, " +
                                                                        "InsertDate, " +
                                                                        "UpdateUser, " +
                                                                        "UpdateDate) " +
                                                                        "Values ( " +
                                                                        " @Code, " +
                                                                        " @Name, " +
                                                                        " 1, " +
                                                                        " @InsertUser, " +
                                                                        " @InsertDate, " +
                                                                        " @UpdateUser, " +
                                                                        " @UpdateDate) ";
            cmdToExecute.CommandType = CommandType.Text;

            _mainConnection.Open();
            Begintrans();

            try
            {
                cmdToExecute.Connection = _mainConnection;
                cmdToExecute.Transaction = _transaction;


                // _BusinessType = oCommonFunction.GetGenerateAutoNumIDWithBeginTrans("PIP_M_BusinessType", "BusinessType", _mainConnection, _transaction, "")
                cmdToExecute.Parameters.AddWithValue("@Code", LogTypeCode);
                cmdToExecute.Parameters.AddWithValue("@Name", LogTypeName);
                cmdToExecute.Parameters.AddWithValue("@InsertUser", InsertUser);
                cmdToExecute.Parameters.AddWithValue("@InsertDate", InsertDate);
                cmdToExecute.Parameters.AddWithValue("@UpdateUser", UpdateUser);
                cmdToExecute.Parameters.AddWithValue("@UpdateDate", UpdateDate);

                // // Execute query.                
                cmdToExecute.ExecuteNonQuery();

                CommitTrans();
                return true;
            }
            catch (Exception ex)
            {
                // // Rollback all changes                
                RollBackTrans();
                // // some error occured. Bubble it to caller and encapsulate Exception object                
                throw new Exception(ex.Message);
            }
            finally
            {
                Dispose();
                cmdToExecute.Dispose();
                oCommonFunction.Dispose();
                oCommonFunction = null;
            }
        }

        public bool Update()
        {
            SqlCommand cmdToExecute = new SqlCommand();
            cmdToExecute.CommandText = "Update Inspec_M_LogType Set " +
                                        "Name = @Name, " +
                                        "UpdateUser = @UpdateUser, " +
                                        "UpdateDate = @UpdateDate " +
                                        " Where Code = @Code ";
            cmdToExecute.CommandType = CommandType.Text;

            // // Use base class' connection object                
            cmdToExecute.Connection = _mainConnection;

            try
            {
                cmdToExecute.Parameters.AddWithValue("@Code", LogTypeCode);
                cmdToExecute.Parameters.AddWithValue("@Name", LogTypeName);
                cmdToExecute.Parameters.AddWithValue("@InsertUser", InsertUser);
                cmdToExecute.Parameters.AddWithValue("@InsertDate", InsertDate);
                cmdToExecute.Parameters.AddWithValue("@UpdateUser", UpdateUser);
                cmdToExecute.Parameters.AddWithValue("@UpdateDate", UpdateDate);

                // // Open connection.                
                _mainConnection.Open();

                // // Execute query.                
                cmdToExecute.ExecuteNonQuery();

                return true;
            }
            catch (Exception ex)
            {
                // // some error occured. Bubble it to caller and encapsulate Exception object                
                throw new Exception(ex.Message);
            }
            finally
            {
                // // Close connection.                
                _mainConnection.Close();
                cmdToExecute.Dispose();
            }
        }

        public DataTable SelectOne(RecStatus recStatus = RecStatus.Current)
        {
            SqlCommand cmdToExecute = new SqlCommand();
            switch (recStatus)
            {
                case RecStatus.Current:
                    cmdToExecute.CommandText = "SELECT top 1 * FROM Inspec_M_LogType WHERE Code = @Code and IsActive =1";
                    break;
                case RecStatus.Next:
                    cmdToExecute.CommandText = "SELECT top 1 * FROM Inspec_M_LogType WHERE Code > @Code and IsActive =1 ORDER BY Code ASC ";
                    break;
                case RecStatus.Previous:
                    cmdToExecute.CommandText = "SELECT top 1 * FROM Inspec_M_LogType" + (string.IsNullOrEmpty(LogTypeCode) ? "WHERE isactive =1 " : " WHERE Code < @Code and isactive = 1 ") + " ORDER BY Code DESC ";
                    break;
            }
            cmdToExecute.CommandType = CommandType.Text;
            DataTable toReturn = new DataTable("Inspec_M_LogType");
            SqlDataAdapter adapter = new SqlDataAdapter(cmdToExecute);

            // // Use base class' connection object                
            cmdToExecute.Connection = _mainConnection;

            try
            {
                cmdToExecute.Parameters.AddWithValue("@Code", LogTypeCode);

                // // Open connection.                
                _mainConnection.Open();

                // // Execute query.                
                adapter.Fill(toReturn);

                if (toReturn.Rows.Count > 0)
                {
                    LogTypeCode = Convert.ToString(toReturn.Rows[0]["Code"]);
                    LogTypeName = Convert.ToString(toReturn.Rows[0]["Name"]);
                    InsertUser = Convert.ToString(toReturn.Rows[0]["InsertUser"]);
                    InsertDate = (DateTime)toReturn.Rows[0]["InsertDate"];
                    UpdateUser = Convert.ToString(toReturn.Rows[0]["UpdateUser"]);
                    UpdateDate = (DateTime)toReturn.Rows[0]["UpdateDate"];
                }

                return toReturn;
            }
            catch (Exception ex)
            {
                // // some error occured. Bubble it to caller and encapsulate Exception object                
                throw new Exception(ex.Message);
            }
            finally
            {
                // // Close connection.                
                _mainConnection.Close();
                cmdToExecute.Dispose();
                adapter.Dispose();
            }
        }

        public DataTable SelectAll()
        {
            SqlCommand cmdToExecute = new SqlCommand();

            cmdToExecute.CommandText = "SELECT * FROM Inspec_M_LogType order by LogType ";
            cmdToExecute.CommandType = CommandType.Text;

            DataTable toReturn = new DataTable("Inspec_M_LogType");
            SqlDataAdapter adapter = new SqlDataAdapter(cmdToExecute);

            cmdToExecute.Connection = _mainConnection;

            try
            {
                _mainConnection.Open();

                adapter.Fill(toReturn);

                return toReturn;
            }
            catch (Exception ex)
            {
                throw new Exception(ex.Message);
            }
            finally
            {
                _mainConnection.Close();
                cmdToExecute.Dispose();
                adapter.Dispose();
            }
        }

        public DataTable SelectLogTypeValid()
        {
            SqlCommand cmdToExecute = new SqlCommand();
            cmdToExecute.CommandText = "SELECT top 1 * FROM Inspec_M_LogType WHERE Code = @Code and IsActive =1";
                  
            cmdToExecute.CommandType = CommandType.Text;
            DataTable toReturn = new DataTable("Inspec_M_LogType");
            SqlDataAdapter adapter = new SqlDataAdapter(cmdToExecute);

            // // Use base class' connection object                
            cmdToExecute.Connection = _mainConnection;

            try
            {
                cmdToExecute.Parameters.AddWithValue("@Code", LogTypeCode);

                // // Open connection.                
                _mainConnection.Open();

                // // Execute query.                
                adapter.Fill(toReturn);

                if (toReturn.Rows.Count > 0)
                {
                    LogTypeCode = Convert.ToString(toReturn.Rows[0]["Code"]);
                    LogTypeName = Convert.ToString(toReturn.Rows[0]["Name"]);
                    InsertUser = Convert.ToString(toReturn.Rows[0]["InsertUser"]);
                    InsertDate = (DateTime)toReturn.Rows[0]["InsertDate"];
                    UpdateUser = Convert.ToString(toReturn.Rows[0]["UpdateUser"]);
                    UpdateDate = (DateTime)toReturn.Rows[0]["UpdateDate"];
                }

                return toReturn;
            }
            catch (Exception ex)
            {
                throw new Exception(ex.Message);
            }
            finally
            {
                _mainConnection.Close();
                cmdToExecute.Dispose();
                adapter.Dispose();
            }
        }

        public bool Delete()
        {
            SqlCommand cmdToExecute = new SqlCommand();

            cmdToExecute.CommandText = "UPDATE Inspec_M_LogType SET IsActive = 0 WHERE Code = @Code";
            cmdToExecute.CommandType = CommandType.Text;

            cmdToExecute.Connection = _mainConnection;

            try
            {
                cmdToExecute.Parameters.AddWithValue("@Code", LogTypeCode);

                // //Open Connection                
                _mainConnection.Open();

                // //Execute Query                
                cmdToExecute.ExecuteNonQuery();

                return true;
            }
            catch (Exception ex)
            {
                // // some error occured. Bubble it to caller and encapsulate Exception object                
                throw new Exception(ex.Message);
            }
            finally
            {
                // // Close connection.                
                _mainConnection.Close();
                cmdToExecute.Dispose();
            }
        }

        public DataTable SelectSLDailyLogType(string MaxRecord, string Condition)
        {
            SqlCommand cmdToExecute = new SqlCommand();

            cmdToExecute.CommandText = "SELECT TOP " + MaxRecord + " ttgi.Code, ttgi.Name " + "FROM Inspec_M_LogType ttgi " + (Condition.Trim() != string.Empty ? "Where " + Condition.Trim() + "and isactive = 1 ": "WHERE isactive = 1 ") + " Order By ttgi.Code ";
            cmdToExecute.CommandType = CommandType.Text;

            DataTable toReturn = new DataTable("Inspec_M_LogType");
            SqlDataAdapter adapter = new SqlDataAdapter(cmdToExecute);

            cmdToExecute.Connection = _mainConnection;

            try
            {
                _mainConnection.Open();

                adapter.Fill(toReturn);

                return toReturn;
            }
            catch (Exception ex)
            {
                throw new Exception(ex.Message);
            }
            finally
            {
                _mainConnection.Close();
                cmdToExecute.Dispose();
                adapter.Dispose();
            }
        }
        #endregion

        #region " Class Property Declarations "
        public string LogTypeCode { get; set; }
        public string LogTypeName { get; set; }
        public string InsertUser { get; set; }
        public DateTime InsertDate { get; set; }
        public string UpdateUser { get; set; }
        public DateTime UpdateDate { get; set; }
        public Boolean IsActive { get; set; }
        #endregion
    }
}

