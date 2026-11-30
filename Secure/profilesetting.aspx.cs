using System;
using System.Data;
using System.Web;
using System.Web.Services;
using System.Web.UI;
using System.Data.SqlClient;
using System.Collections.Generic;
using WAL;

namespace INSPEC.Secure
{
    public partial class profilesetting : System.Web.UI.Page
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            string employeeID = GFC.CurrentEmployeeID();
            if (!IsPostBack)
                LoadOrganizationProfile(employeeID);
        }

        private void LoadOrganizationProfile(string employeeID)
        {
            string sectionList = GFC.GetEmployeeSection(employeeID);
            var sectionIDs = new List<string>();
            var profitCenters = new List<string>();
            using (var br = new WAL.BR.CF())
            {
                DataTable sections = br.EQueryP(@"
SELECT DISTINCT S.SectionID, ISNULL(S.ProfitCenterNo,'') AS ProfitCenterNo
FROM dbo.PIP_M_Section S
WHERE EXISTS (
    SELECT 1 FROM dbo.SplitStringConvertToTable(@SectionList,';') A
    WHERE UPPER(LTRIM(RTRIM(A.val)))=UPPER(LTRIM(RTRIM(S.SectionID)))
)
ORDER BY S.SectionID",
                    new SqlParameter[] { new SqlParameter("@SectionList", sectionList ?? "") });

                foreach (DataRow row in sections.Rows)
                {
                    string sectionID = Convert.ToString(row["SectionID"]).Trim();
                    string profitCenter = Convert.ToString(row["ProfitCenterNo"]).Trim();
                    if (!String.IsNullOrEmpty(sectionID) && !sectionIDs.Contains(sectionID))
                        sectionIDs.Add(sectionID);
                    if (!String.IsNullOrEmpty(profitCenter) && !profitCenters.Contains(profitCenter))
                        profitCenters.Add(profitCenter);
                }
            }
            litSectionID.Text = sectionIDs.Count == 0 ? "-" :
                HttpUtility.HtmlEncode(String.Join(", ", sectionIDs.ToArray()));
            litProfitCenter.Text = profitCenters.Count == 0 ? "-" :
                HttpUtility.HtmlEncode(String.Join(", ", profitCenters.ToArray()));
        }

        [WebMethod]
        public static object SaveSetting(string p_userid, string p_oldpassword, string p_newpassword, string p_theme)
        {
            string employeeID = GFC.CurrentEmployeeID();
            using (var oUser = new WAL.BR.CF())
            {
                DataTable dt = oUser.EQuery(
                    "SELECT UserID, Password FROM SysWebUser WHERE employeeid=@EmployeeID AND IsActive=1",
                    "@EmployeeID=" + employeeID);
                if (dt.Rows.Count != 1) throw new HttpException(401, "The authenticated INSPEC user could not be resolved.");

                string userID = Convert.ToString(dt.Rows[0]["UserID"]).Trim();
                string oldHash = oUser.GetHashStringSQL(p_oldpassword ?? "");
                if (!String.IsNullOrEmpty(p_newpassword) &&
                    Convert.ToString(dt.Rows[0]["Password"]).Trim() != oldHash.Trim())
                    return new { message = "Wrong password" };

                if (!String.IsNullOrEmpty(p_newpassword))
                    oUser.EQuery("UPDATE SysWebUser SET Password=@Password WHERE UserID=@UserID",
                        "@UserID=" + userID + GF.Str2 + "@Password=" + oUser.GetHashStringSQL(p_newpassword));

                DataTable inspecUser = oUser.EQuery(
                    "SELECT TOP 1 UserID, Theme, IsActive, SectionList FROM INSPEC_User WHERE UserID=@EmployeeID",
                    "@EmployeeID=" + employeeID);

                if (inspecUser.Rows.Count == 0)
                {
                    DataTable employee = oUser.EQuery(
                        "SELECT TOP 1 ISNULL(SectionID, '') SectionID FROM M_HRD_Employee WHERE EmployeeID=@EmployeeID",
                        "@EmployeeID=" + employeeID);
                    string sectionList = employee.Rows.Count == 0
                        ? ""
                        : Convert.ToString(employee.Rows[0]["SectionID"]).Trim();

                    oUser.EQuery(
                        @"INSERT INTO INSPEC_User (UserID, Theme, IsActive, SectionList)
                          VALUES (@UserID, @Theme, 1, @SectionList)",
                        "@UserID=" + employeeID + GF.Str2 +
                        "@Theme=" + (p_theme ?? "") + GF.Str2 +
                        "@SectionList=" + sectionList);
                }
                else
                {
                    oUser.EQuery(
                        "UPDATE INSPEC_User SET Theme=@Theme WHERE UserID=@UserID",
                        "@UserID=" + employeeID + GF.Str2 + "@Theme=" + (p_theme ?? ""));
                }

                return new { message = "ok" };
            }
        }
    }
}