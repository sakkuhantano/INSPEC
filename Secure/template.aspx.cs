using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.UI;
using System.Web.Services;
using System.Web.UI.WebControls;
using System.Web.Script.Serialization;
using System.Text;
using System.Data;
using System.Collections;
using System.Globalization;
using System.Data.SqlClient;
using WAL;

namespace INSPEC.Secure
{
    public partial class template : WAL.PB
    {
        private const string INSPEC_MENU_ID = "10011";

        public string ClientContextJson { get; private set; }

        private static List<string> GetAllowedSections(string employeeId)
        {
            return (GFC.GetEmployeeSection(employeeId) ?? "")
                .Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim())
                .Where(x => x != "")
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }


        private static void RequireAllowedSection(string sectionId)
        {
            DataRow user = RequireMenuAccess(INSPEC_MENU_ID);
            string employeeId = Convert.ToString(user["EmployeeID"]).Trim();
            List<string> allowed = GetAllowedSections(employeeId);
            if (String.IsNullOrWhiteSpace(sectionId) || !allowed.Contains(sectionId.Trim(), StringComparer.OrdinalIgnoreCase))
                throw new HttpException(403, "You do not have access to this Section.");
        }
        private void SetClientContext(DataRow user)
        {
            string employeeId = Convert.ToString(user["EmployeeID"]).Trim();
            string userId = Convert.ToString(user["UserID"]).Trim();
            string companyId = Convert.ToString(user["CompanyID"]).Trim();
            string locationId = Convert.ToString(user["LocationID"]).Trim();
            Dictionary<string, object> context = new Dictionary<string, object>();
            context["employeeid"] = employeeId;
            context["userid"] = userId;
            context["companyid"] = companyId;
            context["locationid"] = locationId;
            context["curcompany"] = companyId + ";" + locationId;
            context["section"] = String.Join(";", GetAllowedSections(employeeId).ToArray());
            ClientContextJson = new JavaScriptSerializer().Serialize(context);
        }

        // WebMethods use the authenticated INSPEC Session, never browser-supplied identity.
        private static DataRow RequireMenuAccess(string menuId)
        {
            HttpContext context = HttpContext.Current;
            if (context == null || context.Session == null)
                throw new HttpException(401, "INSPEC session is not available.");

            DataSet login = context.Session[GF.Key_CacheLoggedOnUser] as DataSet;
            if (login == null || !login.Tables.Contains("User") ||
                login.Tables["User"].Rows.Count != 1 ||
                !login.Tables.Contains("UserGroupMenu"))
                throw new HttpException(401, "Please sign in to INSPEC again.");

            DataView permissions = new DataView(login.Tables["UserGroupMenu"]);
            permissions.RowFilter = "MenuID = '" + (menuId ?? "").Replace("'", "''") + "'";
            if (permissions.Count != 1)
                throw new HttpException(403, WAL.GF.MSG_ACCESS_DENIED);

            return login.Tables["User"].Rows[0];
        }

        private static DataRow GetInspecUser()
        {
            return RequireMenuAccess(INSPEC_MENU_ID);
        }

        private static string SessionValue(DataRow user, string column)
        {
            return user.Table.Columns.Contains(column) && user[column] != DBNull.Value
                ? Convert.ToString(user[column]).Trim() : "";
        }

        private static void RequireTemplateAccess(string idTemplate)
        {
            int id;
            if (!Int32.TryParse(idTemplate, out id) || id <= 0)
                throw new HttpException(400, "Invalid Template ID.");
            DataRow user = GetInspecUser();
            string employeeId = SessionValue(user, "EmployeeID");
            string companyId = SessionValue(user, "CompanyID");
            string locationId = SessionValue(user, "LocationID");
            using (var br = new WAL.BR.CF())
            {
                DataTable dt = br.EQuery(@"
SELECT SectionID
FROM dbo.PIP_M_CheckListWOPM
WHERE IDTemplate=@IDTemplate
  AND (
       ISNULL(CompanyScope,'S')='A'
       OR (';' + ISNULL(CompanyLocationList,'') + ';' LIKE '%;' + @CompanyID + @LocationID + ';%')
  )",
                    "@IDTemplate=" + id + GF.Str2 +
                    "@CompanyID=" + companyId + GF.Str2 +
                    "@LocationID=" + locationId);
                if (dt.Rows.Count == 0)
                    throw new HttpException(404, "Template was not found or is not available in this company/location.");
                RequireAllowedSection(GF.GetString(dt.Rows[0]["SectionID"]));
            }
        }

        private static void RequireVersionAccess(string idVersion)
        {
            int id;
            if (!Int32.TryParse(idVersion, out id) || id <= 0)
                throw new HttpException(400, "Invalid Version ID.");
            using (var br = new WAL.BR.CF())
            {
                DataTable dt = br.EQuery(
                    "SELECT IDTemplate FROM dbo.PIP_M_CheckListWOPM_Version WHERE IDVersion=@IDVersion",
                    "@IDVersion=" + id);
                if (dt.Rows.Count == 0)
                    throw new HttpException(404, "Version was not found.");
                RequireTemplateAccess(GF.GetString(dt.Rows[0]["IDTemplate"]));
            }
        }


        private static void RequireVersionStructureBatchAccess(int idVersion, string sectionIds, string subSectionIds, string itemIds, string groupIds)
        {
            bool hasExistingIds = !String.IsNullOrWhiteSpace(sectionIds) || !String.IsNullOrWhiteSpace(subSectionIds) ||
                                  !String.IsNullOrWhiteSpace(itemIds) || !String.IsNullOrWhiteSpace(groupIds);
            if (!hasExistingIds) return;
            if (idVersion <= 0)
                throw new HttpException(403, "New versions cannot reuse existing checklist structure IDs.");

            using (var br = new WAL.BR.CF())
            {
                DataTable invalid = br.EQuery(@"
SELECT TOP 1 EntityType
FROM
(
    SELECT 'SECTION' EntityType
    FROM dbo.SplitStringConvertToTable(@SectionIDs,';') X
    WHERE LTRIM(RTRIM(X.val))<>'' AND NOT EXISTS
        (SELECT 1 FROM dbo.PIP_M_CheckListWOPM_Section S
         WHERE S.IDSection=CONVERT(INT,X.val) AND S.IDVersion=@IDVersion)
    UNION ALL
    SELECT 'SUBSECTION'
    FROM dbo.SplitStringConvertToTable(@SubSectionIDs,';') X
    WHERE LTRIM(RTRIM(X.val))<>'' AND NOT EXISTS
        (SELECT 1 FROM dbo.PIP_M_CheckListWOPM_SubSection SS
         JOIN dbo.PIP_M_CheckListWOPM_Section S ON S.IDSection=SS.IDSection
         WHERE SS.IDSubSection=CONVERT(INT,X.val) AND S.IDVersion=@IDVersion)
    UNION ALL
    SELECT 'ITEM'
    FROM dbo.SplitStringConvertToTable(@ItemIDs,';') X
    WHERE LTRIM(RTRIM(X.val))<>'' AND NOT EXISTS
        (SELECT 1 FROM dbo.PIP_M_CheckListWOPM_Item I
         JOIN dbo.PIP_M_CheckListWOPM_Section S ON S.IDSection=I.IDSection
         WHERE I.IDItem=CONVERT(INT,X.val) AND S.IDVersion=@IDVersion)
    UNION ALL
    SELECT 'GROUP'
    FROM dbo.SplitStringConvertToTable(@GroupIDs,';') X
    WHERE LTRIM(RTRIM(X.val))<>'' AND NOT EXISTS
        (SELECT 1 FROM dbo.PIP_M_CheckListWOPM_ItemGroup G
         JOIN dbo.PIP_M_CheckListWOPM_Item I ON I.IDItem=G.IDItem
         JOIN dbo.PIP_M_CheckListWOPM_Section S ON S.IDSection=I.IDSection
         WHERE G.IDGroup=CONVERT(INT,X.val) AND S.IDVersion=@IDVersion)
) InvalidEntities",
                    "@SectionIDs=" + (sectionIds ?? "") + GF.Str2 +
                    "@SubSectionIDs=" + (subSectionIds ?? "") + GF.Str2 +
                    "@ItemIDs=" + (itemIds ?? "") + GF.Str2 +
                    "@GroupIDs=" + (groupIds ?? "") + GF.Str2 +
                    "@IDVersion=" + idVersion);
                if (invalid.Rows.Count > 0)
                    throw new HttpException(403, "One or more checklist structure IDs do not belong to the selected Version.");
            }
        }

        private static void ApplySessionContext(DataRow user, ref string employeeId, ref string userId,
            ref string companyId, ref string locationId, ref string updateUser)
        {
            employeeId = SessionValue(user, "EmployeeID");
            userId = SessionValue(user, "UserID");
            companyId = SessionValue(user, "CompanyID");
            locationId = SessionValue(user, "LocationID");
            updateUser = employeeId;
        }

        private static bool HasInspecSession()
        {
            HttpContext context = HttpContext.Current;
            if (context == null || context.Session == null)
                return false;

            DataSet login = context.Session[GF.Key_CacheLoggedOnUser] as DataSet;
            return login != null &&
                login.Tables.Contains("User") &&
                login.Tables["User"].Rows.Count == 1 &&
                login.Tables.Contains("UserGroupMenu");
        }

        protected void Page_Load(object sender, EventArgs e)
        {
            // A timed refresh or a direct page request must return the user to
            // the application login page when the INSPEC session no longer exists.
            if (!HasInspecSession())
            {
                Response.Redirect(ResolveUrl("~/default.aspx"), false);
                HttpContext.Current.ApplicationInstance.CompleteRequest();
                return;
            }

            if (base.AllowRead(INSPEC_MENU_ID) != 1)
                throw new Exception(WAL.GF.MSG_ACCESS_DENIED);

            SetClientContext(RequireMenuAccess(INSPEC_MENU_ID));
        }
        [WebMethod(EnableSession = true)]
        public static object GetTemplateExplorerRoot(
            string userId,
            string companyId,
            string locationId,
            string employeeId)
        {
            DataRow inspecUser = RequireMenuAccess(INSPEC_MENU_ID);
            userId = Convert.ToString(inspecUser["UserID"]).Trim();
            employeeId = Convert.ToString(inspecUser["EmployeeID"]).Trim();
            companyId = Convert.ToString(inspecUser["CompanyID"]).Trim();
            locationId = Convert.ToString(inspecUser["LocationID"]).Trim();
            string sectionList = String.Join(";", GetAllowedSections(employeeId).ToArray());
            if (String.IsNullOrWhiteSpace(sectionList)) return new JavaScriptSerializer().Serialize(new object[0]);
            using (var br = new WAL.BR.CF())
            {
                DataTable dt = br.EQuery(@"
SELECT aa.val SectionID,
       TotalTemplate = ISNULL((
           SELECT COUNT(*)
           FROM PIP_M_CheckListWOPM bb
           WHERE bb.SectionID = aa.val AND bb.IsActive=1
             AND (
                 ISNULL(bb.CompanyScope, 'S') = 'A'
                 OR (';' + ISNULL(bb.CompanyLocationList, '') + ';' LIKE '%;' + @CompanyID + @LocationID + ';%')
             )
       ), 0)
FROM dbo.SplitStringConvertToTable(@SectionList, ';') aa
WHERE 1=1
  AND (
      EXISTS (
          SELECT 1
          FROM dbo.SysWebUserCompanyLocation perm
          WHERE perm.AppID = 'INSPEC'
            AND perm.UserID = @UserID
            AND perm.CompanyID = @CompanyID
            AND perm.LocationID = @LocationID
      )
      OR EXISTS (
          SELECT 1
          FROM dbo.F_SelectOneLogin('INSPEC', @EmployeeID, '') loginCompany
          WHERE loginCompany.CompanyID = @CompanyID
            AND loginCompany.LocationID = @LocationID
      )
  )",
                    "@SectionList=" + sectionList
                    + GF.Str2 + "@UserID=" + userId
                    + GF.Str2 + "@CompanyID=" + companyId
                    + GF.Str2 + "@LocationID=" + locationId
                    + GF.Str2 + "@EmployeeID=" + employeeId);

                var data = dt.AsEnumerable()
                    .Select(row => new
                    {
                        SectionID = row.Field<string>("SectionID"),
                        TotalTemplate = row.Field<int>("TotalTemplate")
                    })
                    .ToList();

                JavaScriptSerializer serializer =
                    new JavaScriptSerializer();

                return serializer.Serialize(data);
            }
        }
        [WebMethod(EnableSession = true)]
        public static object GetTemplateVersions(string idTemplate)
        {
            RequireTemplateAccess(idTemplate);
            using (var br = new WAL.BR.CF())
            {
                DataTable dt = br.EQuery(@"
SELECT a.IDVersion, a.Version, a.[Status], a.EffectiveDate, a.StatusOption, a.Remark, RuntimeVersionID=a.IDVersion, a.GroupEquipment, a.RemarkRequiredOptions, a.SummarySampleText, a.IsRemark1Required, a.Remark1Text, a.IsRemark2Required, a.Remark2Text, ISNULL(a.PhotoRequirement,'NONE') PhotoRequirement, ISNULL(a.IsSummaryRequired,1) IsSummaryRequired, ISNULL(a.IsFollowUpRequired,1) IsFollowUpRequired
FROM PIP_M_CheckListWOPM_Version a WHERE a.IDTemplate=@IDTemplate", "@IDTemplate=" + idTemplate);
                var versionList = dt.AsEnumerable().Select(row => new
                {
                    RuntimeVersionID = Convert.ToInt32(row["RuntimeVersionID"]),
                    IDVersion = Convert.ToInt32(row["IDVersion"]),
                    Version = row.Field<string>("Version"),
                    Status = row.Field<string>("Status"),
                    StatusOption = String.IsNullOrWhiteSpace(GF.GetString(row["StatusOption"]))
                        ? new string[0]
                        : GF.GetString(row["StatusOption"]).Split(';'),
                    // Handle nilai NULL untuk tanggal agar menghasilkan null di JSON
                    EffectiveDate = row["EffectiveDate"] == DBNull.Value ? null : Convert.ToDateTime(row["EffectiveDate"]).ToString("yyyy-MM-dd"),

                    // Handle nilai NULL untuk string agar tetap aman
                    Remark = row["Remark"] == DBNull.Value ? null : row.Field<string>("Remark"),
                    GroupEquipment = GF.GetString(row["GroupEquipment"]),
                    RemarkRequiredOptions = String.IsNullOrWhiteSpace(GF.GetString(row["RemarkRequiredOptions"])) ? new string[0] : GF.GetString(row["RemarkRequiredOptions"]).Split(';'),
                    SummarySampleText = GF.GetString(row["SummarySampleText"]),
                    IsRemark1Required = Convert.ToBoolean(row["IsRemark1Required"]),
                    Remark1Text = GF.GetString(row["Remark1Text"]),
                    IsRemark2Required = Convert.ToBoolean(row["IsRemark2Required"]),
                    Remark2Text = GF.GetString(row["Remark2Text"]),
                    PhotoRequirement = new[] { "NONE", "BEFORE", "AFTER", "BOTH" }.Contains(GF.GetString(row["PhotoRequirement"]).ToUpperInvariant()) ? GF.GetString(row["PhotoRequirement"]).ToUpperInvariant() : "NONE",
                    IsSummaryRequired = row["IsSummaryRequired"] == DBNull.Value || Convert.ToBoolean(row["IsSummaryRequired"]),
                    IsFollowUpRequired = row["IsFollowUpRequired"] == DBNull.Value || Convert.ToBoolean(row["IsFollowUpRequired"])
                }).ToList();

                JavaScriptSerializer serializer = new JavaScriptSerializer();
                return serializer.Serialize(versionList);


            }
        }
        [WebMethod(EnableSession = true)]
        public static object GetVersionStructure(string idVersion)
        {
            RequireVersionAccess(idVersion);
            using (var br = new WAL.BR.CF())
            {
                DataSet ds = br.EQuery_DS(@"
SELECT IDVersion, A.IDTemplate, B.TemplateNo, B.TemplateName, A.Version, A.Status, A.EffectiveDate, A.Remark, A.StatusOption StatusOptionRaw, A.GroupEquipment, A.RemarkRequiredOptions RemarkRequiredOptionsRaw, A.SummarySampleText, A.IsRemark1Required, A.Remark1Text, A.IsRemark2Required, A.Remark2Text, ISNULL(A.PhotoRequirement,'NONE') PhotoRequirement, ISNULL(A.IsSummaryRequired,1) IsSummaryRequired, ISNULL(A.IsFollowUpRequired,1) IsFollowUpRequired
FROM PIP_M_CheckListWOPM_Version A JOIN PIP_M_CheckListWOPM B ON B.IDTemplate = A.IDTemplate 
WHERE IDVersion = @IDVersion;

SELECT IDSection, SectionName, DisplayOrder 
FROM PIP_M_CheckListWOPM_Section WHERE IDVersion = @IDVersion ORDER BY DisplayOrder;

SELECT A.IDItem, A.IDSection, A.IDSubSection, A.ItemLabel, A.ItemType, A.DisplayOrder, A.Unit, 
        a.IsRemark1Required, a.IsRemark2Required, a.IsRemark1Mandatory, a.IsRemark2Mandatory, a.Remark1Text, a.Remark2Text, a.IsUseDefaultRemark1, a.IsUseDefaultRemark2, A.IsValueRequired, a.ShowUnitInRange, 
        UseDefaultOption=CAST((CASE WHEN a.ItemType='OPTION' AND ISNULL(a.OptionList,'')='' THEN 1 ELSE 0 END) AS BIT), 
        a.OptionList OptionListRaw, a.RemarkRequiredOptions RemarkRequiredOptionsRaw, a.MinValue, a.MaxValue, a.MinTolerance, a.MaxTolerance, a.ModelCode, a.IsToleranceRequired
FROM PIP_M_CheckListWOPM_Item A JOIN PIP_M_CheckListWOPM_Section B ON B.IDSection = A.IDSection 
WHERE B.IDVersion = @IDVersion ORDER BY A.DisplayOrder;

SELECT A.IDGroup, A.IDItem, A.GroupName, FieldListRaw=A.FieldList, A.Unit, A.DisplayOrder
FROM PIP_M_CheckListWOPM_ItemGroup A JOIN PIP_M_CheckListWOPM_Item B ON B.IDItem = A.IDItem
JOIN PIP_M_CheckListWOPM_Section C ON C.IDSection = B.IDSection 
WHERE C.IDVersion = @IDVersion ORDER BY A.DisplayOrder;

SELECT SS.IDSubSection, SS.IDSection, SS.SubSectionName, SS.DisplayOrder
FROM PIP_M_CheckListWOPM_SubSection SS
JOIN PIP_M_CheckListWOPM_Section SEC ON SEC.IDSection=SS.IDSection
WHERE SEC.IDVersion=@IDVersion ORDER BY SS.DisplayOrder;

SELECT R.IDItem,R.RepeatMode,R.ColumnCount,R.ObjectLabel,R.CountMode,R.FixedCount,R.MinCount,R.MaxCount,R.IsCalculateVarMtd,R.VarianceFactor,R.VarianceFactorLabel
FROM dbo.PIP_M_CheckListWOPM_ItemRepeat R
JOIN dbo.PIP_M_CheckListWOPM_Item I ON I.IDItem=R.IDItem
JOIN dbo.PIP_M_CheckListWOPM_Section S ON S.IDSection=I.IDSection
WHERE S.IDVersion=@IDVersion;

SELECT F.IDItem,F.IDRepeat,F.FieldLabel,F.FieldType,F.OptionList,F.Unit,F.MinValue,F.MaxValue,F.IsRequired,F.GroupName,F.DisplayOrder,F.MinInclusive,F.MaxInclusive
FROM dbo.PIP_M_CheckListWOPM_ItemRepeatField F
JOIN dbo.PIP_M_CheckListWOPM_Item I ON I.IDItem=F.IDItem
JOIN dbo.PIP_M_CheckListWOPM_Section S ON S.IDSection=I.IDSection
WHERE S.IDVersion=@IDVersion
ORDER BY F.IDItem,F.DisplayOrder,F.IDRepeat;",
"@IDVersion=" + idVersion);
                if (ds.Tables[0].Rows.Count == 0) return "{}";

                DataRow versionRow = ds.Tables[0].Rows[0];
                DataTable dtSections = ds.Tables[1];
                DataTable dtItems = ds.Tables[2];
                DataTable dtGroups = ds.Tables[3];
                DataTable dtSubSections = ds.Tables[4];
                DataTable dtRepeat = ds.Tables[5];
                DataTable dtRepeatFields = ds.Tables[6];

                // Build indexes once. Re-filtering every DataTable for every Section
                // and Item made large Version structures scale like Sections x Items.
                var subSectionsBySection = dtSubSections.AsEnumerable()
                    .ToLookup(row => Convert.ToInt32(row["IDSection"]));
                var itemsBySection = dtItems.AsEnumerable()
                    .ToLookup(row => Convert.ToInt32(row["IDSection"]));
                var groupsByItem = dtGroups.AsEnumerable()
                    .ToLookup(row => Convert.ToInt32(row["IDItem"]));
                var repeatsByItem = dtRepeat.AsEnumerable()
                    .ToLookup(row => Convert.ToInt32(row["IDItem"]));
                var repeatFieldsByItem = dtRepeatFields.AsEnumerable()
                    .ToLookup(row => Convert.ToInt32(row["IDItem"]));
                var result = new
                {
                    VersionInfo = new
                    {
                        IDVersion = Convert.ToInt32(versionRow["IDVersion"]),
                        RuntimeVersionID = Convert.ToInt32(versionRow["IDVersion"]),
                        IDTemplate = Convert.ToInt32(versionRow["IDTemplate"]),
                        TemplateNo = versionRow["TemplateNo"].ToString(),
                        TemplateName = versionRow["TemplateName"].ToString(),
                        Version = versionRow["Version"].ToString(),
                        Status = versionRow["Status"].ToString(),
                        EffectiveDate = versionRow["EffectiveDate"] == DBNull.Value ? null : Convert.ToDateTime(versionRow["EffectiveDate"]).ToString("yyyy-MM-dd"),
                        Remark = versionRow["Remark"] == DBNull.Value ? null : versionRow["Remark"].ToString(),
                        GroupEquipment = GF.GetString(versionRow["GroupEquipment"]),
                        SummarySampleText = GF.GetString(versionRow["SummarySampleText"]),
                        IsRemark1Required = Convert.ToBoolean(versionRow["IsRemark1Required"]),
                        Remark1Text = GF.GetString(versionRow["Remark1Text"]),
                        IsRemark2Required = Convert.ToBoolean(versionRow["IsRemark2Required"]),
                        Remark2Text = GF.GetString(versionRow["Remark2Text"]),
                        PhotoRequirement = new[] { "NONE", "BEFORE", "AFTER", "BOTH" }.Contains(GF.GetString(versionRow["PhotoRequirement"]).ToUpperInvariant()) ? GF.GetString(versionRow["PhotoRequirement"]).ToUpperInvariant() : "NONE",
                        IsSummaryRequired = versionRow["IsSummaryRequired"] == DBNull.Value || Convert.ToBoolean(versionRow["IsSummaryRequired"]),
                        IsFollowUpRequired = versionRow["IsFollowUpRequired"] == DBNull.Value || Convert.ToBoolean(versionRow["IsFollowUpRequired"]),
                        RemarkRequiredOptions = String.IsNullOrWhiteSpace(GF.GetString(versionRow["RemarkRequiredOptionsRaw"])) ? new string[0] : GF.GetString(versionRow["RemarkRequiredOptionsRaw"]).Split(';'),
                        // Mengubah string koma "OK;MF;NA" dari DB menjadi array ["OK","MF","NA"]
                        StatusOption = versionRow["StatusOptionRaw"] == DBNull.Value ? new string[0] : versionRow["StatusOptionRaw"].ToString().Split(';')
                    },
                    Sections = dtSections.AsEnumerable().Select(secRow =>
                    {
                        int idSection = Convert.ToInt32(secRow["IDSection"]);

                        return new
                        {
                            IDSection = idSection,
                            RuntimeSectionID = idSection,
                            SectionName = secRow["SectionName"].ToString(),
                            DisplayOrder = Convert.ToInt32(secRow["DisplayOrder"]),
                            SubSections = subSectionsBySection[idSection]
                                .Select(subRow => new
                                {
                                    IDSubSection = Convert.ToInt32(subRow["IDSubSection"]),
                                    RuntimeSubSectionID = Convert.ToInt32(subRow["IDSubSection"]),
                                    IDSection = idSection,
                                    RuntimeSectionID = idSection,
                                    SubSectionName = subRow["SubSectionName"].ToString(),
                                    DisplayOrder = Convert.ToInt32(subRow["DisplayOrder"])
                                }).ToList(),

                            Items = itemsBySection[idSection]
                                .Select(itemRow =>
                                {
                                    int idItem = Convert.ToInt32(itemRow["IDItem"]);
                                    string itemType = itemRow["ItemType"].ToString();

                                    return new
                                    {
                                        IDItem = idItem,
                                        RuntimeItemID = idItem,
                                        IDSubSection = itemRow["IDSubSection"] == DBNull.Value ? 0 : Convert.ToInt32(itemRow["IDSubSection"]),
                                        RuntimeSubSectionID = itemRow["IDSubSection"] == DBNull.Value ? 0 : Convert.ToInt32(itemRow["IDSubSection"]),
                                        ItemName = itemRow["ItemLabel"].ToString(),
                                        ItemType = itemType,
                                        DisplayOrder = Convert.ToInt32(itemRow["DisplayOrder"]),
                                        Unit = itemRow["Unit"].ToString(),
                                        ModelCode = itemRow["ModelCode"].ToString(),
                                        IsRemark1Required = Convert.ToBoolean(itemRow["IsRemark1Required"]),
                                        IsRemark2Required = Convert.ToBoolean(itemRow["IsRemark2Required"]),
                                        IsRemark1Mandatory = Convert.ToBoolean(itemRow["IsRemark1Mandatory"]),
                                        IsRemark2Mandatory = Convert.ToBoolean(itemRow["IsRemark2Mandatory"]),
                                        IsUseDefaultRemark1 = Convert.ToBoolean(itemRow["IsUseDefaultRemark1"]),
                                        IsUseDefaultRemark2 = Convert.ToBoolean(itemRow["IsUseDefaultRemark2"]),
                                        Remark1Text = itemRow["Remark1Text"] == DBNull.Value ? "Remark" : itemRow["Remark1Text"].ToString(),
                                        Remark2Text = itemRow["Remark2Text"] == DBNull.Value ? "Remark" : itemRow["Remark2Text"].ToString(),
                                        IsValueRequired = Convert.ToBoolean(itemRow["IsValueRequired"]),
                                        ShowUnitInRange = Convert.ToBoolean(itemRow["ShowUnitInRange"]),
                                        UseDefaultOption = Convert.ToBoolean(itemRow["UseDefaultOption"]),
                                        //UseTolerance = (GF.GetDecimal(itemRow["MinTolerance"]) != 0 || GF.GetDecimal(itemRow["MaxTolerance"]) != 0),
                                        UseTolerance = GF.GetBoolean(itemRow["IsToleranceRequired"]),
                                        OptionList = itemRow["OptionListRaw"] == DBNull.Value || string.IsNullOrEmpty(itemRow["OptionListRaw"].ToString())
                                                     ? new string[0]
                                                     : itemRow["OptionListRaw"].ToString().Split(';'),
                                        RemarkRequiredOptions = String.IsNullOrWhiteSpace(GF.GetString(itemRow["RemarkRequiredOptionsRaw"])) ? new string[0] : GF.GetString(itemRow["RemarkRequiredOptionsRaw"]).Split(';'),

                                        MinValue = itemRow["MinValue"] == DBNull.Value ? null : (decimal?)Convert.ToDecimal(itemRow["MinValue"]),
                                        MaxValue = itemRow["MaxValue"] == DBNull.Value ? null : (decimal?)Convert.ToDecimal(itemRow["MaxValue"]),
                                        MinTolerance = itemRow["MinTolerance"] == DBNull.Value ? null : (decimal?)Convert.ToDecimal(itemRow["MinTolerance"]),
                                        MaxTolerance = itemRow["MaxTolerance"] == DBNull.Value ? null : (decimal?)Convert.ToDecimal(itemRow["MaxTolerance"]),

                                        // LOGIKA PENGISIAN GROUPS BERDASARKAN ITEMTYPE
                                        Groups = itemType == "GROUP"
                                            ? groupsByItem[idItem]
                                                .Select(gRow => (object)new
                                                { // <-- Tambahkan (object) di sini
                                                    GroupName = gRow["GroupName"].ToString(),
                                                    FieldList = gRow["FieldListRaw"] == DBNull.Value ? new string[0] : gRow["FieldListRaw"].ToString().Split(';'),
                                                    Unit = gRow["Unit"].ToString(),
                                                    RuntimeGroupID = Convert.ToInt32(gRow["IDGroup"]),
                                                    IDGroup = Convert.ToInt32(gRow["IDGroup"])
                                                }).ToList()
                                            : new List<object>(),
                                        Repeat = itemType == "REPEAT"
                                            ? repeatsByItem[idItem]
                                                .Select(rRow => new
                                                {
                                                    RepeatMode = rRow["RepeatMode"].ToString(),
                                                    ColumnCount = Convert.ToInt32(rRow["ColumnCount"]),
                                                    ObjectLabel = GF.GetString(rRow["ObjectLabel"]),
                                                    CountMode = rRow["CountMode"].ToString(),
                                                    FixedCount = rRow["FixedCount"] == DBNull.Value ? (int?)null : Convert.ToInt32(rRow["FixedCount"]),
                                                    MinCount = rRow["MinCount"] == DBNull.Value ? (int?)null : Convert.ToInt32(rRow["MinCount"]),
                                                    MaxCount = rRow["MaxCount"] == DBNull.Value ? (int?)null : Convert.ToInt32(rRow["MaxCount"]),
                                                    IsCalculateVarMtd = Convert.ToBoolean(rRow["IsCalculateVarMtd"]),
                                                    VarianceFactor = rRow["VarianceFactor"] == DBNull.Value ? 1m : Convert.ToDecimal(rRow["VarianceFactor"]),
                                                    VarianceFactorLabel = GF.GetString(rRow["VarianceFactorLabel"])
                                                }).FirstOrDefault()
                                            : null,
                                        RepeatFields = itemType == "REPEAT"
                                            ? repeatFieldsByItem[idItem]
                                                .Select(fRow => (object)new
                                                {
                                                    IDRepeat = Convert.ToInt32(fRow["IDRepeat"]),
                                                    FieldLabel = fRow["FieldLabel"].ToString(),
                                                    FieldType = fRow["FieldType"].ToString(),
                                                    OptionList = String.IsNullOrWhiteSpace(GF.GetString(fRow["OptionList"])) ? new string[0] : GF.GetString(fRow["OptionList"]).Split(';'),
                                                    Unit = GF.GetString(fRow["Unit"]),
                                                    MinValue = fRow["MinValue"] == DBNull.Value ? (decimal?)null : Convert.ToDecimal(fRow["MinValue"]),
                                                    MaxValue = fRow["MaxValue"] == DBNull.Value ? (decimal?)null : Convert.ToDecimal(fRow["MaxValue"]),
                                                    MinInclusive = fRow["MinInclusive"] == DBNull.Value || Convert.ToBoolean(fRow["MinInclusive"]),
                                                    MaxInclusive = fRow["MaxInclusive"] == DBNull.Value || Convert.ToBoolean(fRow["MaxInclusive"]),
                                                    IsRequired = Convert.ToBoolean(fRow["IsRequired"]),
                                                    GroupName = GF.GetString(fRow["GroupName"]),
                                                    DisplayOrder = Convert.ToInt32(fRow["DisplayOrder"])
                                                }).ToList()
                                            : new List<object>()
                                    };
                                }).ToList()
                        };
                    }).ToList()

                };

                // 3. Serialisasi menggunakan JavaScriptSerializer bawaan .NET lama
                JavaScriptSerializer serializer = new JavaScriptSerializer();

                // Opsional: perbesar max json length jika data struktur form sangat besar
                serializer.MaxJsonLength = 2147483647;

                return serializer.Serialize(result);


            }
        }

        [WebMethod(EnableSession = true)]
        public static object GetTemplatesBySection(
            string sectionId,
            string companyId,
            string locationId,
            string employeeId,
            string userId)
        {
            DataRow inspecUser = RequireMenuAccess(INSPEC_MENU_ID);
            userId = Convert.ToString(inspecUser["UserID"]).Trim();
            employeeId = Convert.ToString(inspecUser["EmployeeID"]).Trim();
            companyId = Convert.ToString(inspecUser["CompanyID"]).Trim();
            locationId = Convert.ToString(inspecUser["LocationID"]).Trim();
            RequireAllowedSection(sectionId);
            using (var br = new WAL.BR.CF())
            {
                DataTable dt = br.EQuery(@"
SELECT a.IDTemplate,
       a.TemplateNo,
       a.TemplateName,
       a.IsActive,
       a.SectionID,
       a.TemplateType,
       a.InspectionTypeCode,
       ISNULL(a.InspectionTypeDetailCode,'') InspectionTypeDetailCode,
       a.CompanyScope,
       HasActiveVersion = CAST(
           CASE WHEN EXISTS (
               SELECT 1
               FROM PIP_M_CheckListWOPM_Version aa
               WHERE aa.IDTemplate = a.IDTemplate
                 AND aa.Status = 'Active'
           ) THEN 1 ELSE 0 END AS BIT),
       CanDeleted = CAST(
           CASE WHEN NOT EXISTS (
               SELECT 1
               FROM PIP_M_CheckListWOPM_Version aa
               WHERE aa.IDTemplate = a.IDTemplate
                 AND aa.Status = 'Active'
           ) THEN 1 ELSE 0 END AS BIT),
       Revision = CONVERT(varchar(23), a.UpdateDate, 121)
           + '|' + CONVERT(varchar(20), (
               SELECT COUNT(*)
               FROM PIP_M_CheckListWOPM_Version rv
               WHERE rv.IDTemplate = a.IDTemplate
           ))
           + '|' + ISNULL(CONVERT(varchar(23), (
               SELECT MAX(rv.UpdateDate)
               FROM PIP_M_CheckListWOPM_Version rv
               WHERE rv.IDTemplate = a.IDTemplate
           )), ''),
       RuntimeTemplateID = a.IDTemplate
FROM PIP_M_CheckListWOPM a
WHERE a.SectionID = @SectionID AND a.IsActive=1
  AND (
      EXISTS (
          SELECT 1
          FROM dbo.SysWebUserCompanyLocation perm
          WHERE perm.AppID = 'INSPEC'
            AND perm.UserID = @UserID
            AND perm.CompanyID = @CompanyID
            AND perm.LocationID = @LocationID
      )
      OR EXISTS (
          SELECT 1
          FROM dbo.F_SelectOneLogin('INSPEC', @EmployeeID, '') loginCompany
          WHERE loginCompany.CompanyID = @CompanyID
            AND loginCompany.LocationID = @LocationID
      )
  )
  AND (
      ISNULL(a.CompanyScope, 'S') = 'A'
      OR (';' + ISNULL(a.CompanyLocationList, '') + ';' LIKE '%;' + @CompanyID + @LocationID + ';%')
  )",
                    "@SectionID=" + sectionId
                    + GF.Str2 + "@CompanyID=" + companyId
                    + GF.Str2 + "@LocationID=" + locationId
                    + GF.Str2 + "@EmployeeID=" + employeeId
                    + GF.Str2 + "@UserID=" + userId);

                var versionList = dt.AsEnumerable().Select(row => new
                {
                    RuntimeTemplateID = Convert.ToInt32(row["RuntimeTemplateID"]),
                    IDTemplate = Convert.ToInt32(row["IDTemplate"]),
                    TemplateNo = row.Field<string>("TemplateNo"),
                    TemplateName = row.Field<string>("TemplateName"),
                    SectionID = row.Field<string>("SectionID"),
                    TemplateType = GF.GetString(row["TemplateType"]) == ""
                        ? "W" : GF.GetString(row["TemplateType"]),
                    InspectionTypeCode = GF.GetString(row["InspectionTypeCode"]),
                    InspectionTypeDetailCode = GF.GetString(row["InspectionTypeDetailCode"]),
                    CompanyScope = GF.GetString(row["CompanyScope"]) == ""
                        ? "S" : GF.GetString(row["CompanyScope"]),
                    IsActive = Convert.ToBoolean(row.Field<Boolean>("IsActive")),
                    HasActiveVersion = Convert.ToBoolean(row.Field<Boolean>("HasActiveVersion")),
                    CanDeleted = Convert.ToBoolean(row.Field<Boolean>("CanDeleted")),
                    Revision = GF.GetString(row["Revision"])
                }).ToList();

                JavaScriptSerializer serializer = new JavaScriptSerializer();
                return serializer.Serialize(versionList);
            }
        }

        [WebMethod(EnableSession = true)]
        public static object GetTemplateSectionRevision(string sectionId, string companyId, string locationId, string employeeId, string userId)
        {
            DataRow inspecUser = RequireMenuAccess(INSPEC_MENU_ID);
            userId = Convert.ToString(inspecUser["UserID"]).Trim();
            employeeId = Convert.ToString(inspecUser["EmployeeID"]).Trim();
            companyId = Convert.ToString(inspecUser["CompanyID"]).Trim();
            locationId = Convert.ToString(inspecUser["LocationID"]).Trim();
            RequireAllowedSection(sectionId);

            using (var br = new WAL.BR.CF())
            {
                DataTable dt = br.EQuery(@"
SELECT
    a.IDTemplate,
    Revision = CONVERT(varchar(23), a.UpdateDate, 121)
        + '|' + CONVERT(varchar(20), (
            SELECT COUNT(*)
            FROM PIP_M_CheckListWOPM_Version rv
            WHERE rv.IDTemplate = a.IDTemplate
        ))
        + '|' + ISNULL(CONVERT(varchar(23), (
            SELECT MAX(rv.UpdateDate)
            FROM PIP_M_CheckListWOPM_Version rv
            WHERE rv.IDTemplate = a.IDTemplate
        )), '')
FROM PIP_M_CheckListWOPM a
WHERE a.SectionID = @SectionID
  AND a.IsActive = 1
  AND (
      ISNULL(a.CompanyScope, 'S') = 'A'
      OR (';' + ISNULL(a.CompanyLocationList, '') + ';' LIKE '%;' + @CompanyID + @LocationID + ';%')
  )
  AND (
      EXISTS (
          SELECT 1
          FROM dbo.SysWebUserCompanyLocation perm
          WHERE perm.AppID = 'INSPEC'
            AND perm.UserID = @UserID
            AND perm.CompanyID = @CompanyID
            AND perm.LocationID = @LocationID
      )
      OR EXISTS (
          SELECT 1
          FROM dbo.F_SelectOneLogin('INSPEC', @EmployeeID, '') loginCompany
          WHERE loginCompany.CompanyID = @CompanyID
            AND loginCompany.LocationID = @LocationID
      )
  )",
                    "@SectionID=" + sectionId
                    + GF.Str2 + "@CompanyID=" + companyId
                    + GF.Str2 + "@LocationID=" + locationId
                    + GF.Str2 + "@EmployeeID=" + employeeId
                    + GF.Str2 + "@UserID=" + userId);

                var templates = dt.AsEnumerable().Select(row => new
                {
                    IDTemplate = Convert.ToInt32(row["IDTemplate"]),
                    Revision = GF.GetString(row["Revision"])
                }).ToList();

                JavaScriptSerializer serializer = new JavaScriptSerializer();
                return serializer.Serialize(new
                {
                    SectionID = sectionId,
                    Templates = templates
                });
            }
        }

        [WebMethod(EnableSession = true)]
        public static object ValidateTemplate(string req)
        {
            RequireMenuAccess(INSPEC_MENU_ID);
            // Inisialisasi hasil menggunakan gaya penulisan C# 5.0 ke bawah
            JavaScriptSerializer js = new JavaScriptSerializer();
            Dictionary<string, object> root = js.Deserialize<Dictionary<string, object>>(req);

            var r = new Dictionary<string, object>();
            r.Add("success", true);
            r.Add("firstError", null);

            // Ambil nilai dengan pengecekan manual yang aman untuk VS 2013
            string templateNo = "";
            string version = "";
            int idTemplate = 0;
            int idVersion = 0;
            string sectionID = "";
            if (root.ContainsKey("Template"))
            {
                var template = root["Template"] as Dictionary<string, object>;
                templateNo = template["TemplateNo"].ToString();
                idTemplate = Convert.ToInt32(template["IDTemplate"]);
                sectionID = template["SectionID"].ToString();
                RequireAllowedSection(sectionID);
                if (idTemplate > 0) RequireTemplateAccess(idTemplate.ToString());
            }

            var errorDetails = new Dictionary<string, string>();
            string _errMsg = "";
            if (root.ContainsKey("Version"))
            {
                var ver = root["Version"] as Dictionary<string, object>;
                var verInfo = ver["VersionInfo"] as Dictionary<string, object>;
                version = verInfo["Version"].ToString();
                idVersion = Convert.ToInt32(verInfo["IDVersion"]);
                ArrayList sections = (ArrayList)ver["Sections"];
                foreach (Dictionary<string, object> sec in sections)
                {
                    ArrayList items = (ArrayList)sec["Items"];
                    foreach (Dictionary<string, object> item in items)
                    {
                        string itemType = Convert.ToString(item["ItemType"]);
                        if (itemType == "REPEAT")
                        {
                            ArrayList repeatFieldsForValidation = item.ContainsKey("RepeatFields") ? item["RepeatFields"] as ArrayList : null;
                            Dictionary<string, object> repeatConfigForValidation = item.ContainsKey("Repeat") ? item["Repeat"] as Dictionary<string, object> : null;
                            bool calculateVarMtdForValidation = repeatConfigForValidation != null
                                && repeatConfigForValidation.ContainsKey("IsCalculateVarMtd")
                                && repeatConfigForValidation["IsCalculateVarMtd"] != null
                                && Convert.ToBoolean(repeatConfigForValidation["IsCalculateVarMtd"]);

                            if ((repeatFieldsForValidation == null || repeatFieldsForValidation.Count < 2) && _errMsg == "")
                            {
                                errorDetails.Add("type", "ITEM");
                                errorDetails.Add("field", "RepeatFields");
                                _errMsg = "REPEAT must contain at least 2 child fields.";
                                errorDetails.Add("message", _errMsg);
                            }
                            else if (calculateVarMtdForValidation && _errMsg == "")
                            {
                                if (repeatFieldsForValidation.Count != 2)
                                    _errMsg = "REPEAT calculation requires exactly 2 child fields: Start and Stop.";
                                else
                                {
                                    Dictionary<string, object> firstFieldForValidation = repeatFieldsForValidation[0] as Dictionary<string, object>;
                                    Dictionary<string, object> secondFieldForValidation = repeatFieldsForValidation[1] as Dictionary<string, object>;
                                    string firstType = firstFieldForValidation != null && firstFieldForValidation.ContainsKey("FieldType")
                                        ? Convert.ToString(firstFieldForValidation["FieldType"]).Trim().ToUpperInvariant() : "";
                                    string secondType = secondFieldForValidation != null && secondFieldForValidation.ContainsKey("FieldType")
                                        ? Convert.ToString(secondFieldForValidation["FieldType"]).Trim().ToUpperInvariant() : "";
                                    if (firstType != secondType || (firstType != "NUMBER" && firstType != "TIME"))
                                        _errMsg = "REPEAT calculation only supports matching NUMBER/NUMBER or TIME/TIME fields.";
                                    else if (firstType == "NUMBER")
                                    {
                                        object factorValue = repeatConfigForValidation.ContainsKey("VarianceFactor")
                                            ? repeatConfigForValidation["VarianceFactor"] : null;
                                        decimal validationFactor;
                                        string factorText = factorValue == null ? "1" : Convert.ToString(factorValue, CultureInfo.InvariantCulture);
                                        if (!Decimal.TryParse(factorText, NumberStyles.Number, CultureInfo.InvariantCulture, out validationFactor) ||
                                            validationFactor <= 0m || validationFactor > 999999999999.999999m ||
                                            Decimal.Round(validationFactor, 6) != validationFactor)
                                            _errMsg = "REPEAT numeric multiplier must be positive, no greater than 999999999999.999999, and have at most 6 decimal places.";
                                    }
                                }

                                if (_errMsg != "")
                                {
                                    errorDetails.Add("type", "ITEM");
                                    errorDetails.Add("field", "RepeatFields");
                                    errorDetails.Add("message", _errMsg);
                                }
                            }
                        }
                        bool useTolerance =
                            (itemType == "INPUT" || itemType == "RANGE")
                            &&
                            item.ContainsKey("UseTolerance")
                            &&
                            Convert.ToBoolean(item["UseTolerance"]);
                        // INPUT limits/tolerances are optional: NULL, empty and zero mean unset.
                        // Preserve the existing RANGE requirement when UseTolerance is enabled.
                        if (useTolerance && itemType == "RANGE")
                        {
                            string minTol = GF.GetString(item["MinTolerance"]);
                            string maxTol = GF.GetString(item["MaxTolerance"]);
                            if (String.IsNullOrWhiteSpace(minTol) && _errMsg == "")
                            {
                                errorDetails.Add("type", "ITEM");
                                errorDetails.Add("field", "MinTolerance");
                                _errMsg = "Min Tolerance must be filled.";
                                errorDetails.Add("message", _errMsg);
                            }
                            if (String.IsNullOrWhiteSpace(maxTol) && _errMsg == "")
                            {
                                errorDetails.Add("type", "ITEM");
                                errorDetails.Add("field", "MaxTolerance");
                                _errMsg = "Max Tolerance must be filled.";
                                errorDetails.Add("message", _errMsg);
                            }
                        }

                        bool useDefault =
                            item.ContainsKey("UseDefaultOption")
                            &&
                            Convert.ToBoolean(item["UseDefaultOption"]);

                        if (itemType == "OPTION" && !useDefault)
                        {
                            ArrayList options = item["OptionList"] as ArrayList;
                            if ((options == null || options.Count == 0) && _errMsg == "")
                            {
                                errorDetails.Add("type", "ITEM");
                                errorDetails.Add("field", "OptionList");
                                _errMsg = "Option List is required.";
                                errorDetails.Add("message", _errMsg);
                            }
                        }
                    }
                }
            }
            if (_errMsg != "")
            {
                r["success"] = false;
                r["firstError"] = errorDetails;
                return r;
            }

            RequireAllowedSection(sectionID);
            if (idTemplate > 0) RequireTemplateAccess(idTemplate.ToString());
            using (var br = new WAL.BR.CF())
            {
                // 1. Validasi Duplikasi Nomor Template
                string queryTemplate = @"
            SELECT IDTemplate FROM PIP_M_CheckListWOPM
            WHERE TemplateNo=@TemplateNo AND IDTemplate<>@IDTemplate";

                string paramsTemplate = "@TemplateNo=" + templateNo + GF.Str2 +
                                         "@IDTemplate=" + idTemplate;

                if (br.EQuery(queryTemplate, paramsTemplate).Rows.Count > 0)
                {
                    r["success"] = false;

                    errorDetails.Add("type", "TEMPLATE");
                    errorDetails.Add("field", "TemplateNo");
                    errorDetails.Add("message", "Template No already exists.");

                    r["firstError"] = errorDetails;
                    return r;
                }

                // 2. Validasi Duplikasi Versi
                string queryVersion = @"
            SELECT A.* FROM PIP_M_CheckListWOPM_Version A
            INNER JOIN PIP_M_CheckListWOPM B ON A.IDTemplate=B.IDTemplate
            WHERE B.SectionID=@SectionID AND B.TemplateNo=@TemplateNo
            AND A.Version=@Version AND A.IDVersion<>@IDVersion";

                string paramsVersion = "@SectionID=" + sectionID + GF.Str2 +
                                       "@TemplateNo=" + templateNo + GF.Str2 +
                                       "@Version=" + version + GF.Str2 +
                                       "@IDVersion=" + idVersion;

                if (br.EQuery(queryVersion, paramsVersion).Rows.Count > 0)
                {
                    r["success"] = false;

                    //Dictionary<string, string> errorDetails = new Dictionary<string, string>();
                    errorDetails.Add("type", "VERSION");
                    errorDetails.Add("field", "Version");
                    errorDetails.Add("message", "Version already exists.");

                    r["firstError"] = errorDetails;
                    return r;
                }
            }

            return r;
        }
        [WebMethod(EnableSession = true)]
        public static object SaveAllTemplate(string payload)
        {
            RequireMenuAccess(INSPEC_MENU_ID);
            /*
{
    "EmployeeID": "sa",
    "Published": "",
	"Templates":
	[
		{
		"Template":
			{
				  "RuntimeTemplateID": 1,
				  "IDTemplate": 1,
				  "TemplateNo": "5.6.3.3_R2",
				  "TemplateName": "CHECKLIST EQUIPMENT CENTRIFUGAL CHILLER",
				  "SectionID": "ACON",
				  "IsActive": true,
				  "HasActiveVersion": true,
				  "CanDeleted": false
		   },
		"Version":
			{
				"VersionInfo": {
				   "IDVersion": 1,
				   "RuntimeVersionID": 1,
				   "IDTemplate": 1,
				   "TemplateNo": "5.6.3.3_R2",
				   "TemplateName": "CHECKLIST EQUIPMENT CENTRIFUGAL CHILLER",
				   "Version": "1.0",
				   "Status": "Active",
				   "EffectiveDate": "2026-03-01",
				   "Remark": " ",
				   "StatusOption": [
					  "OK",
					  "MF"
				   ]
				},
				"Sections": [
				   {
					  "IDSection": 1,
					  "RuntimeSectionID": 1,
					  "SectionName": "Periksa operasi unit, Oil",
					  "DisplayOrder": 1,
					  "Items": [
						{
						   "IDItem": 17,
						   "RuntimeItemID": 17,
						   "ItemName": "Purge Operating Mode",
						   "ItemType": "OPTION",
						   "DisplayOrder": 2,
						   "Unit": "",
						   "IsRemarkRequired": true,
						   "IsValueRequired": true,
						   "ShowUnitInRange": false,
						   "UseDefaultOption": false,
						   "OptionList": [
							  "Adaptive",
							  "Auto",
							  "Manual"
						   ],
						   "MinValue": null,
						   "MaxValue": null,
						   "Groups": []
						},	  
						{
						   "IDItem": 77,
						   "RuntimeItemID": 77,
						   "ItemName": "Periksa MCCB, Magnetic Contactor, Timer Switch, Relay, VSD",
						   "ItemType": "GROUP",
						   "DisplayOrder": 4,
						   "Unit": "",
						   "IsRemarkRequired": false,
						   "IsValueRequired": false,
						   "ShowUnitInRange": false,
						   "UseDefaultOption": false,
						   "OptionList": [],
						   "MinValue": null,
						   "MaxValue": null,
						   "Groups": [
							  {
								 "GroupName": "Voltage",
								 "FieldList": [
									"RS",
									"RT",
									"ST"
								 ],
								 "Unit": "V",
								 "RuntimeGroupID": 77,
								 "IDGroup": 1
							  },
							  {
								 "GroupName": "Ampere",
								 "FieldList": [
									"R",
									"S",
									"T"
								 ],
								 "Unit": "A",
								 "RuntimeGroupID": 77,
								 "IDGroup": 2
							  }
						   ]
						}	
					 ]
				   }
				]
			},
		"Deleted":
			{
			  "templates": [{"IDTemplate":1}],
			  "versions": [{"IDTemplate":1,"IDVersion":1}]
			}
		}
	]
};
            */
            string saveStage = "Deserialize payload";
            try
            {
                JavaScriptSerializer js = new JavaScriptSerializer();
                js.MaxJsonLength = Int32.MaxValue;

                Dictionary<string, object> root = js.Deserialize<Dictionary<string, object>>(payload);
                saveStage = "Read authenticated session and initialize save tables";
                DataRow inspecUser = RequireMenuAccess(INSPEC_MENU_ID);
                string employeeID = SessionValue(inspecUser, "EmployeeID");
                string companyId = SessionValue(inspecUser, "CompanyID");
                string locationId = SessionValue(inspecUser, "LocationID");
                string isPublished = root.ContainsKey("Published") ? Convert.ToString(root["Published"]) : "";
                DataTable dtTemplate = new DataTable();
                for (int i = 1; i <= 5; i++)
                    dtTemplate.Columns.Add("C" + i + "", typeof(System.String));
                DataTable dtVersion = new DataTable();
                for (int i = 1; i <= 13; i++)
                    dtVersion.Columns.Add("C" + i + "", typeof(System.String));
                DataTable dtSection = new DataTable();
                for (int i = 1; i <= 5; i++)
                    dtSection.Columns.Add("C" + i + "", typeof(System.String));
                DataTable dtSubSection = new DataTable();
                for (int i = 1; i <= 5; i++)
                    dtSubSection.Columns.Add("C" + i + "", typeof(System.String));
                DataTable dtItem = new DataTable();
                for (int i = 1; i <= 25; i++)
                    dtItem.Columns.Add("C" + i + "", typeof(System.String));
                List<Tuple<int, int, bool, bool>> versionFlags = new List<Tuple<int, int, bool, bool>>();
                DataTable dtGroup = new DataTable();
                for (int i = 1; i <= 7; i++)
                    dtGroup.Columns.Add("C" + i + "", typeof(System.String));
                DataTable dtRepeatConfig = new DataTable();
                for (int i = 1; i <= 13; i++)
                    dtRepeatConfig.Columns.Add("C" + i, typeof(System.String));
                DataTable dtRepeatField = new DataTable();
                for (int i = 1; i <= 13; i++)
                    dtRepeatField.Columns.Add("C" + i, typeof(System.String));
                DataTable dtDeletedTemplate = new DataTable();
                dtDeletedTemplate.Columns.Add("C1", typeof(System.String));
                dtDeletedTemplate.Columns.Add("C2", typeof(System.String));
                DataTable dtDeletedVersion = new DataTable();
                dtDeletedVersion.Columns.Add("C1", typeof(System.String));
                dtDeletedVersion.Columns.Add("C2", typeof(System.String));

                if (root.ContainsKey("Templates") && root["Templates"] is ArrayList)
                {
                    ArrayList templatesArray = (ArrayList)root["Templates"];

                    // Loop setiap elemen template di dalam array
                    foreach (Dictionary<string, object> templateNode in templatesArray)
                    {
                        saveStage = "Validate and parse template/version structure";
                        int accessTemplateId = 0;
                        if (templateNode.ContainsKey("Template") && templateNode["Template"] != null)
                        {
                            Dictionary<string, object> accessTemplate = (Dictionary<string, object>)templateNode["Template"];
                            string accessSection = Convert.ToString(accessTemplate["SectionID"]);
                            RequireAllowedSection(accessSection);
                            accessTemplateId = Convert.ToInt32(accessTemplate["IDTemplate"]);
                            if (accessTemplateId > 0)
                            {
                                RequireTemplateAccess(accessTemplateId.ToString());

                                // Optimistic concurrency: the browser must save against the
                                // same persisted Template/Version revision it loaded.
                                string clientRevision = accessTemplate.ContainsKey("Revision")
                                    ? Convert.ToString(accessTemplate["Revision"])
                                    : "";

                                using (var revisionBr = new WAL.BR.CF())
                                {
                                    DataTable revisionDt = revisionBr.EQuery(@"
SELECT Revision = CONVERT(varchar(23), T.UpdateDate, 121)
    + '|' + CONVERT(varchar(20), (
        SELECT COUNT(*)
        FROM dbo.PIP_M_CheckListWOPM_Version V
        WHERE V.IDTemplate = T.IDTemplate
    ))
    + '|' + ISNULL(CONVERT(varchar(23), (
        SELECT MAX(V.UpdateDate)
        FROM dbo.PIP_M_CheckListWOPM_Version V
        WHERE V.IDTemplate = T.IDTemplate
    )), '')
FROM dbo.PIP_M_CheckListWOPM T
WHERE T.IDTemplate=@IDTemplate",
                                        "@IDTemplate=" + accessTemplateId);

                                    string serverRevision = revisionDt.Rows.Count == 0
                                        ? ""
                                        : Convert.ToString(revisionDt.Rows[0]["Revision"]);

                                    if (String.IsNullOrWhiteSpace(clientRevision) ||
                                        !String.Equals(clientRevision, serverRevision, StringComparison.Ordinal))
                                    {
                                        throw new HttpException(
                                            409,
                                            "Template changed by another user. Reload the latest Template before saving.");
                                    }
                                }
                            }
                        }
                        if (templateNode.ContainsKey("Version") && templateNode["Version"] != null)
                        {
                            Dictionary<string, object> accessVersionRoot = (Dictionary<string, object>)templateNode["Version"];
                            if (accessVersionRoot.ContainsKey("VersionInfo") && accessVersionRoot["VersionInfo"] != null)
                            {
                                Dictionary<string, object> accessVersionInfo = (Dictionary<string, object>)accessVersionRoot["VersionInfo"];
                                int accessVersionId = Convert.ToInt32(accessVersionInfo["IDVersion"]);
                                if (accessVersionId > 0)
                                {
                                    RequireVersionAccess(accessVersionId.ToString());
                                    using (var ownerBr = new WAL.BR.CF())
                                    {
                                        DataTable ownerDt = ownerBr.EQuery("SELECT IDTemplate FROM dbo.PIP_M_CheckListWOPM_Version WHERE IDVersion=@IDVersion", "@IDVersion=" + accessVersionId);
                                        if (ownerDt.Rows.Count == 0 || (accessTemplateId > 0 && Convert.ToInt32(ownerDt.Rows[0]["IDTemplate"]) != accessTemplateId))
                                            throw new HttpException(403, "Version does not belong to the selected Template.");
                                    }
                                }
                                ArrayList accessSections = accessVersionRoot.ContainsKey("Sections") ? accessVersionRoot["Sections"] as ArrayList : null;
                                List<int> sectionIds = new List<int>();
                                List<int> subSectionIds = new List<int>();
                                List<int> itemIds = new List<int>();
                                List<int> groupIds = new List<int>();
                                if (accessSections != null)
                                {
                                    foreach (Dictionary<string, object> accessSec in accessSections)
                                    {
                                        int existingSectionId = Convert.ToInt32(accessSec["IDSection"]);
                                        if (existingSectionId > 0) sectionIds.Add(existingSectionId);
                                        ArrayList accessSubs = accessSec.ContainsKey("SubSections") ? accessSec["SubSections"] as ArrayList : null;
                                        if (accessSubs != null)
                                            foreach (Dictionary<string, object> accessSub in accessSubs)
                                            {
                                                int existingSubSectionId = Convert.ToInt32(accessSub["IDSubSection"]);
                                                if (existingSubSectionId > 0) subSectionIds.Add(existingSubSectionId);
                                            }
                                        ArrayList accessItems = accessSec.ContainsKey("Items") ? accessSec["Items"] as ArrayList : null;
                                        if (accessItems != null)
                                            foreach (Dictionary<string, object> accessItem in accessItems)
                                            {
                                                int existingItemId = Convert.ToInt32(accessItem["IDItem"]);
                                                if (existingItemId > 0) itemIds.Add(existingItemId);
                                                ArrayList accessGroups = accessItem.ContainsKey("Groups") ? accessItem["Groups"] as ArrayList : null;
                                                if (accessGroups != null)
                                                    foreach (Dictionary<string, object> accessGroup in accessGroups)
                                                    {
                                                        int existingGroupId = Convert.ToInt32(accessGroup["IDGroup"]);
                                                        if (existingGroupId > 0) groupIds.Add(existingGroupId);
                                                    }
                                            }
                                    }
                                }
                                RequireVersionStructureBatchAccess(accessVersionId,
                                    String.Join(";", sectionIds), String.Join(";", subSectionIds),
                                    String.Join(";", itemIds), String.Join(";", groupIds));
                            }
                        }
                        #region 1. Parsing dtTemplate
                        int idTemplateFromVersion = 0;
                        if (templateNode.ContainsKey("Template") && templateNode["Template"] != null)
                        {
                            var templateData = (Dictionary<string, object>)templateNode["Template"];
                            string submittedTemplateNo = Convert.ToString(templateData["TemplateNo"] ?? "").Trim();
                            // Type_N_Tbl_C5 stores TemplateNo in a 10-character column.
                            // Reject oversized values here instead of letting SQL Server
                            // truncate the TVP and subsequently fail Version/Section identity mapping.
                            if (submittedTemplateNo.Length > 10)
                                throw new Exception("Template No '" + submittedTemplateNo + "' exceeds the 10-character database limit. Correct the Template No before Save All.");

                            DataRow row = dtTemplate.NewRow();
                            idTemplateFromVersion = Convert.ToInt32(templateData["RuntimeTemplateID"]);
                            row["C1"] = Convert.ToInt32(templateData["IDTemplate"]);
                            row["C2"] = idTemplateFromVersion;
                            row["C3"] = submittedTemplateNo;
                            row["C4"] = templateData["TemplateName"];
                            row["C5"] = templateData["SectionID"];
                            dtTemplate.Rows.Add(row);
                        }
                        #endregion

                        #region 2. Parsing dtVersion, dtSection, dtItem, dtGroup
                        int idVersion = 0;
                        int runtimeVersionID = 0;
                        if (templateNode.ContainsKey("Version") && templateNode["Version"] != null)
                        {
                            var versionRoot = (Dictionary<string, object>)templateNode["Version"];

                            // A. VersionInfo
                            if (versionRoot.ContainsKey("VersionInfo") && versionRoot["VersionInfo"] != null)
                            {
                                var vInfo = (Dictionary<string, object>)versionRoot["VersionInfo"];
                                idVersion = Convert.ToInt32(vInfo["IDVersion"]);
                                runtimeVersionID = Convert.ToInt32(vInfo["RuntimeVersionID"]);
                                bool isSummaryRequired = !vInfo.ContainsKey("IsSummaryRequired") || vInfo["IsSummaryRequired"] == null || Convert.ToBoolean(vInfo["IsSummaryRequired"]);
                                bool isFollowUpRequired = !vInfo.ContainsKey("IsFollowUpRequired") || vInfo["IsFollowUpRequired"] == null || Convert.ToBoolean(vInfo["IsFollowUpRequired"]);
                                versionFlags.Add(Tuple.Create(idVersion, runtimeVersionID, isSummaryRequired, isFollowUpRequired));
                                string statusOptionStr = "";
                                if (vInfo.ContainsKey("StatusOption") && vInfo["StatusOption"] is ArrayList)
                                {
                                    var optList = (ArrayList)vInfo["StatusOption"];
                                    statusOptionStr = string.Join(";", optList.ToArray());
                                }
                                string versionRemarkRequiredOptionsStr = "";
                                if (vInfo.ContainsKey("RemarkRequiredOptions") && vInfo["RemarkRequiredOptions"] is ArrayList)
                                {
                                    var requiredOptions = (ArrayList)vInfo["RemarkRequiredOptions"];
                                    versionRemarkRequiredOptionsStr = string.Join(";", requiredOptions.ToArray());
                                }

                                DataRow vRow = dtVersion.NewRow();
                                vRow["C1"] = idVersion;
                                vRow["C2"] = runtimeVersionID;
                                vRow["C3"] = idTemplateFromVersion;
                                vRow["C4"] = vInfo["Version"];
                                vRow["C5"] = vInfo["Remark"];
                                vRow["C6"] = vInfo["Status"];
                                vRow["C7"] = vInfo["EffectiveDate"];
                                vRow["C8"] = statusOptionStr;
                                vRow["C9"] = vInfo["GroupEquipment"];
                                vRow["C10"] = vInfo.ContainsKey("SummarySampleText") ? GF.GetString(vInfo["SummarySampleText"]) : "";
                                vRow["C11"] = versionRemarkRequiredOptionsStr;
                                vRow["C12"] = (vInfo.ContainsKey("IsRemark1Required") && Convert.ToBoolean(vInfo["IsRemark1Required"]) ? "1" : "0") + "|" + (vInfo.ContainsKey("Remark1Text") ? GF.GetString(vInfo["Remark1Text"]) : "Remark");
                                vRow["C13"] = (vInfo.ContainsKey("IsRemark2Required") && Convert.ToBoolean(vInfo["IsRemark2Required"]) ? "1" : "0") + "|" + (vInfo.ContainsKey("Remark2Text") ? GF.GetString(vInfo["Remark2Text"]) : "Remark") + "|" + (vInfo.ContainsKey("PhotoRequirement") ? GF.GetString(vInfo["PhotoRequirement"]) : "NONE");
                                dtVersion.Rows.Add(vRow);
                            }

                            // B. Sections -> Items -> Groups
                            if (versionRoot.ContainsKey("Sections") && versionRoot["Sections"] is ArrayList)
                            {
                                var sectionsList = (ArrayList)versionRoot["Sections"];
                                foreach (Dictionary<string, object> section in sectionsList)
                                {
                                    int idSection = Convert.ToInt32(section["IDSection"]);

                                    DataRow sRow = dtSection.NewRow();
                                    sRow["C1"] = idSection;
                                    sRow["C2"] = section["RuntimeSectionID"];
                                    sRow["C3"] = runtimeVersionID;
                                    sRow["C4"] = section["SectionName"];
                                    sRow["C5"] = section.ContainsKey("DisplayOrder") ? section["DisplayOrder"] : dtSection.Rows.Count + 1;
                                    dtSection.Rows.Add(sRow);

                                    if (section.ContainsKey("SubSections") && section["SubSections"] is ArrayList)
                                    {
                                        foreach (Dictionary<string, object> subSection in (ArrayList)section["SubSections"])
                                        {
                                            DataRow subRow = dtSubSection.NewRow();
                                            subRow["C1"] = subSection.ContainsKey("IDSubSection") ? subSection["IDSubSection"] : 0;
                                            subRow["C2"] = subSection["RuntimeSubSectionID"];
                                            subRow["C3"] = section["RuntimeSectionID"];
                                            subRow["C4"] = subSection["SubSectionName"];
                                            subRow["C5"] = subSection.ContainsKey("DisplayOrder") ? subSection["DisplayOrder"] : dtSubSection.Rows.Count + 1;
                                            dtSubSection.Rows.Add(subRow);
                                        }
                                    }

                                    if (section.ContainsKey("Items") && section["Items"] is ArrayList)
                                    {
                                        var itemsList = (ArrayList)section["Items"];
                                        foreach (Dictionary<string, object> item in itemsList)
                                        {
                                            int idItem = Convert.ToInt32(item["IDItem"]);
                                            int runtimeItemID = item.ContainsKey("RuntimeItemID") ? Convert.ToInt32(item["RuntimeItemID"]) : idItem;

                                            string optionListStr = "";
                                            if (item.ContainsKey("OptionList") && item["OptionList"] is ArrayList)
                                            {
                                                var optList = (ArrayList)item["OptionList"];
                                                optionListStr = string.Join(";", optList.ToArray());
                                            }
                                            string itemRemarkRequiredOptionsStr = "";
                                            if (item.ContainsKey("RemarkRequiredOptions") && item["RemarkRequiredOptions"] is ArrayList)
                                            {
                                                var requiredOptions = (ArrayList)item["RemarkRequiredOptions"];
                                                itemRemarkRequiredOptionsStr = string.Join(";", requiredOptions.ToArray());
                                            }

                                            string itemType = Convert.ToString(item["ItemType"]);
                                            DataRow iRow = dtItem.NewRow();
                                            iRow["C1"] = idItem;
                                            iRow["C2"] = item["RuntimeItemID"];
                                            iRow["C3"] = section["RuntimeSectionID"];
                                            // Preserve Unicode comparison symbols through the legacy VARCHAR TVP (C4).
                                            // Control-character placeholders are restored to NVARCHAR in the stored procedure.
                                            iRow["C4"] = Convert.ToString(item["ItemName"] ?? "")
                                                .Replace("\u2264", "\u001E")
                                                .Replace("\u2265", "\u001F");
                                            iRow["C5"] = item["ItemType"];
                                            iRow["C6"] = (itemType == "TEXT" || itemType == "TIME") ? "" : item["Unit"];
                                            iRow["C7"] = item.ContainsKey("IsRemark1Required") ? (item["IsRemark1Required"] ?? false) : (item.ContainsKey("IsRemarkRequired") ? (item["IsRemarkRequired"] ?? false) : false);
                                            iRow["C18"] = item.ContainsKey("IsRemark2Required") ? item["IsRemark2Required"] : false;
                                            iRow["C19"] = item.ContainsKey("Remark1Text") ? item["Remark1Text"] : "Remark";
                                            iRow["C20"] = item.ContainsKey("Remark2Text") ? item["Remark2Text"] : "Remark";
                                            iRow["C8"] = item.ContainsKey("IsValueRequired") ? (item["IsValueRequired"] ?? false) : false;
                                            iRow["C9"] = item.ContainsKey("ShowUnitInRange") ? (item["ShowUnitInRange"] ?? false) : false;
                                            iRow["C10"] = optionListStr;
                                            if (Convert.ToString(item["MinValue"]) == "")
                                                iRow["C11"] = "0";
                                            else
                                                iRow["C11"] = Convert.ToString(item["MinValue"]);
                                            if (Convert.ToString(item["MaxValue"]) == "")
                                                iRow["C12"] = "0";
                                            else
                                                iRow["C12"] = Convert.ToString(item["MaxValue"]);
                                            if (Convert.ToString(item["MinTolerance"]) == "")
                                                iRow["C13"] = "0";
                                            else
                                                iRow["C13"] = Convert.ToString(item["MinTolerance"]);
                                            if (Convert.ToString(item["MaxTolerance"]) == "")
                                                iRow["C14"] = "0";
                                            else
                                                iRow["C14"] = Convert.ToString(item["MaxTolerance"]);
                                            iRow["C15"] = item["ModelCode"];
                                            iRow["C16"] = (itemType == "INPUT" || itemType == "RANGE") && Convert.ToBoolean(item["UseTolerance"]);
                                            iRow["C17"] = itemRemarkRequiredOptionsStr;
                                            iRow["C21"] = item.ContainsKey("RuntimeSubSectionID") ? item["RuntimeSubSectionID"] : 0;
                                            iRow["C23"] = item.ContainsKey("IsUseDefaultRemark1") && Convert.ToBoolean(item["IsUseDefaultRemark1"]) ? "1" : "0";
                                            iRow["C24"] = item.ContainsKey("IsUseDefaultRemark2") && Convert.ToBoolean(item["IsUseDefaultRemark2"]) ? "1" : "0";
                                            iRow["C25"] = (item.ContainsKey("IsRemark1Mandatory") && Convert.ToBoolean(item["IsRemark1Mandatory"]) ? "1" : "0") + "|" + (item.ContainsKey("IsRemark2Mandatory") && Convert.ToBoolean(item["IsRemark2Mandatory"]) ? "1" : "0");
                                            iRow["C22"] = item.ContainsKey("DisplayOrder") ? item["DisplayOrder"] : 0;
                                            dtItem.Rows.Add(iRow);

                                            if (item.ContainsKey("Groups") && item["Groups"] is ArrayList)
                                            {
                                                var groupsList = (ArrayList)item["Groups"];
                                                foreach (Dictionary<string, object> group in groupsList)
                                                {
                                                    string fieldListStr = "";
                                                    if (group.ContainsKey("FieldList") && group["FieldList"] is ArrayList)
                                                    {
                                                        var fList = (ArrayList)group["FieldList"];
                                                        fieldListStr = string.Join(";", fList.ToArray());
                                                    }

                                                    DataRow gRow = dtGroup.NewRow();
                                                    gRow["C1"] = group["IDGroup"];
                                                    gRow["C2"] = group["RuntimeGroupID"];
                                                    gRow["C3"] = item["RuntimeItemID"];
                                                    gRow["C4"] = group["GroupName"];
                                                    gRow["C5"] = fieldListStr;
                                                    gRow["C6"] = group["Unit"];
                                                    // Preserve the editor's Group order; SQL uses a deterministic fallback only for legacy payloads.
                                                    gRow["C7"] = group.ContainsKey("DisplayOrder") ? group["DisplayOrder"] : (dtGroup.Rows.Count + 1);
                                                    dtGroup.Rows.Add(gRow);
                                                }
                                            }

                                            // Native REPEAT configuration. Child fields use stable numeric IDRepeat values;
                                            // RuntimeItemID is resolved to the database ID inside the save procedure.
                                            if (itemType == "REPEAT")
                                            {
                                                Dictionary<string, object> repeat = item.ContainsKey("Repeat") ? item["Repeat"] as Dictionary<string, object> : null;
                                                ArrayList repeatFields = item.ContainsKey("RepeatFields") ? item["RepeatFields"] as ArrayList : null;
                                                if (repeat == null || repeatFields == null)
                                                    throw new Exception("REPEAT item '" + Convert.ToString(item["ItemName"]) + "' must have configuration and child fields.");
                                                bool isCalculateVarMtd = repeat.ContainsKey("IsCalculateVarMtd") && repeat["IsCalculateVarMtd"] != null && Convert.ToBoolean(repeat["IsCalculateVarMtd"]);
                                                if (repeatFields.Count < 2)
                                                    throw new Exception("REPEAT item '" + Convert.ToString(item["ItemName"]) + "' must have at least 2 child fields.");
                                                if (isCalculateVarMtd)
                                                {
                                                    if (repeatFields.Count != 2)
                                                        throw new Exception("REPEAT calculation requires exactly 2 child fields: Start (field 1) and Stop (field 2).");
                                                    var calculationTypes = repeatFields.Cast<object>()
                                                        .Select(x => x as Dictionary<string, object>)
                                                        .Select(x => x == null ? "" : Convert.ToString(x.ContainsKey("FieldType") ? x["FieldType"] : "").Trim().ToUpperInvariant())
                                                        .ToArray();
                                                    if (calculationTypes[0] != calculationTypes[1] ||
                                                        (calculationTypes[0] != "TIME" && calculationTypes[0] != "NUMBER"))
                                                        throw new Exception("REPEAT calculation only supports matching TIME/TIME or NUMBER/NUMBER fields. Field 1 is Start and field 2 is Stop.");
                                                }

                                                decimal varianceFactor = 1m;
                                                string varianceFactorLabel = "";
                                                if (isCalculateVarMtd && repeatFields.Count == 2)
                                                {
                                                    Dictionary<string, object> firstRepeatField = repeatFields[0] as Dictionary<string, object>;
                                                    string calculationType = firstRepeatField == null ? "" : Convert.ToString(firstRepeatField.ContainsKey("FieldType") ? firstRepeatField["FieldType"] : "").Trim().ToUpperInvariant();
                                                    if (calculationType == "NUMBER")
                                                    {
                                                        object factorValue = repeat.ContainsKey("VarianceFactor") ? repeat["VarianceFactor"] : null;
                                                        string factorText = factorValue == null ? "1" : Convert.ToString(factorValue, CultureInfo.InvariantCulture);
                                                        if (!Decimal.TryParse(factorText, NumberStyles.Number, CultureInfo.InvariantCulture, out varianceFactor) ||
                                                            varianceFactor <= 0m || varianceFactor > 999999999999.999999m ||
                                                            Decimal.Round(varianceFactor, 6) != varianceFactor)
                                                            throw new Exception("REPEAT numeric multiplier must be positive, no greater than 999999999999.999999, and have at most 6 decimal places.");
                                                        varianceFactorLabel = GF.GetString(repeat.ContainsKey("VarianceFactorLabel") ? repeat["VarianceFactorLabel"] : null).Trim();
                                                        if (varianceFactorLabel.Length > 100)
                                                            throw new Exception("REPEAT third textbox label is limited to 100 characters.");
                                                    }
                                                }

                                                string repeatMode = Convert.ToString(repeat.ContainsKey("RepeatMode") ? repeat["RepeatMode"] : "FIELDS").ToUpperInvariant();
                                                if (isCalculateVarMtd) repeatMode = "FIELDS";
                                                string countMode = Convert.ToString(repeat.ContainsKey("CountMode") ? repeat["CountMode"] : "FLEX").ToUpperInvariant();
                                                if (repeatMode != "FIELDS" && repeatMode != "OBJECTS")
                                                    throw new Exception("Invalid REPEAT mode.");
                                                if (countMode != "FIXED" && countMode != "FLEX")
                                                    throw new Exception("Invalid REPEAT count mode.");

                                                string repeatObjectLabel = repeat.ContainsKey("ObjectLabel") ? GF.GetString(repeat["ObjectLabel"]) : "Object";
                                                if (repeatObjectLabel.Length > 100) throw new Exception("REPEAT object label is limited to 100 characters.");
                                                DataRow repeatRow = dtRepeatConfig.NewRow();
                                                repeatRow["C1"] = idItem.ToString(CultureInfo.InvariantCulture);
                                                repeatRow["C2"] = runtimeItemID.ToString(CultureInfo.InvariantCulture);
                                                repeatRow["C3"] = repeatMode;
                                                repeatRow["C4"] = isCalculateVarMtd ? "2" : Convert.ToString(repeat.ContainsKey("ColumnCount") ? repeat["ColumnCount"] : 3);
                                                repeatRow["C5"] = repeatObjectLabel;
                                                repeatRow["C6"] = countMode;
                                                repeatRow["C7"] = repeat.ContainsKey("FixedCount") && repeat["FixedCount"] != null ? Convert.ToString(repeat["FixedCount"], CultureInfo.InvariantCulture) : "";
                                                repeatRow["C8"] = repeat.ContainsKey("MinCount") && repeat["MinCount"] != null ? Convert.ToString(repeat["MinCount"], CultureInfo.InvariantCulture) : "";
                                                repeatRow["C9"] = repeat.ContainsKey("MaxCount") && repeat["MaxCount"] != null ? Convert.ToString(repeat["MaxCount"], CultureInfo.InvariantCulture) : "";
                                                repeatRow["C10"] = isCalculateVarMtd ? "1" : "0";
                                                repeatRow["C11"] = varianceFactor.ToString("0.######", CultureInfo.InvariantCulture);
                                                repeatRow["C12"] = varianceFactorLabel;
                                                repeatRow["C13"] = "";
                                                dtRepeatConfig.Rows.Add(repeatRow);

                                                var repeatFieldIDs = new HashSet<int>();
                                                foreach (object repeatFieldNode in repeatFields)
                                                {
                                                    Dictionary<string, object> repeatField = repeatFieldNode as Dictionary<string, object>;
                                                    if (repeatField == null) throw new Exception("Invalid REPEAT child field.");
                                                    int idRepeat = repeatField.ContainsKey("IDRepeat") && repeatField["IDRepeat"] != null ? Convert.ToInt32(repeatField["IDRepeat"], CultureInfo.InvariantCulture) : 0;
                                                    int runtimeRepeatID = repeatField.ContainsKey("RuntimeRepeatID") && repeatField["RuntimeRepeatID"] != null ? Convert.ToInt32(repeatField["RuntimeRepeatID"], CultureInfo.InvariantCulture) : 0;
                                                    int repeatIdentity = idRepeat > 0 ? idRepeat : runtimeRepeatID;
                                                    string fieldType = Convert.ToString(repeatField.ContainsKey("FieldType") ? repeatField["FieldType"] : "").Trim().ToUpperInvariant();
                                                    string fieldLabel = repeatField.ContainsKey("FieldLabel") ? GF.GetString(repeatField["FieldLabel"]) : "";
                                                    string fieldUnit = repeatField.ContainsKey("Unit") ? GF.GetString(repeatField["Unit"]) : "";
                                                    string fieldGroup = repeatField.ContainsKey("GroupName") ? GF.GetString(repeatField["GroupName"]) : "";
                                                    if (repeatIdentity == 0 || (idRepeat <= 0 && runtimeRepeatID >= 0))
                                                        throw new Exception("Every REPEAT child field requires a persisted IDRepeat or a negative RuntimeRepeatID.");
                                                    if (!repeatFieldIDs.Add(repeatIdentity))
                                                        throw new Exception("Duplicate IDRepeat " + repeatIdentity.ToString(CultureInfo.InvariantCulture) + " in one REPEAT item.");
                                                    if (fieldLabel.Length == 0 || fieldLabel.Length > 100) throw new Exception("REPEAT child field label is required and limited to 100 characters.");
                                                    if (fieldUnit.Length > 30 || fieldGroup.Length > 100) throw new Exception("REPEAT unit is limited to 30 characters and group heading to 100 characters.");
                                                    if (fieldType != "NUMBER" && fieldType != "RANGE" && fieldType != "OPTION" && fieldType != "TEXT" && fieldType != "TIME")
                                                        throw new Exception("REPEAT child fields support NUMBER, RANGE, OPTION, TEXT, and TIME only.");

                                                    ArrayList childOptions = repeatField.ContainsKey("OptionList") ? repeatField["OptionList"] as ArrayList : null;
                                                    string childOptionList = childOptions == null ? Convert.ToString(repeatField.ContainsKey("OptionList") ? repeatField["OptionList"] : "") : String.Join(";", childOptions.ToArray());
                                                    if (childOptionList.Length > 1000) throw new Exception("REPEAT OPTION list is limited to 1000 characters.");
                                                    if (fieldType == "OPTION" && String.IsNullOrWhiteSpace(childOptionList)) throw new Exception("REPEAT OPTION child requires at least one option.");
                                                    DataRow fieldRow = dtRepeatField.NewRow();
                                                    fieldRow["C1"] = runtimeItemID.ToString(CultureInfo.InvariantCulture);
                                                    fieldRow["C2"] = repeatIdentity.ToString(CultureInfo.InvariantCulture);
                                                    fieldRow["C3"] = fieldLabel;
                                                    fieldRow["C4"] = fieldType;
                                                    fieldRow["C5"] = childOptionList;
                                                    fieldRow["C6"] = fieldUnit;
                                                    fieldRow["C7"] = repeatField.ContainsKey("MinValue") && repeatField["MinValue"] != null ? Convert.ToString(repeatField["MinValue"], CultureInfo.InvariantCulture) : "";
                                                    fieldRow["C8"] = repeatField.ContainsKey("MaxValue") && repeatField["MaxValue"] != null ? Convert.ToString(repeatField["MaxValue"], CultureInfo.InvariantCulture) : "";
                                                    fieldRow["C9"] = "1"; // REPEAT child fields are always mandatory.
                                                    fieldRow["C10"] = fieldGroup;
                                                    fieldRow["C11"] = repeatField.ContainsKey("DisplayOrder") ? Convert.ToString(repeatField["DisplayOrder"], CultureInfo.InvariantCulture) : (dtRepeatField.Rows.Count + 1).ToString(CultureInfo.InvariantCulture);
                                                    fieldRow["C12"] = !repeatField.ContainsKey("MinInclusive") || repeatField["MinInclusive"] == null || Convert.ToBoolean(repeatField["MinInclusive"]) ? "1" : "0";
                                                    fieldRow["C13"] = !repeatField.ContainsKey("MaxInclusive") || repeatField["MaxInclusive"] == null || Convert.ToBoolean(repeatField["MaxInclusive"]) ? "1" : "0";
                                                    dtRepeatField.Rows.Add(fieldRow);
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }
                        #endregion

                    }
                    #region 3. Parsing dtDeletedTemplate dan dtDeletedVersion
                    if (root.ContainsKey("Deleted") && root["Deleted"] != null)
                    {
                        var deletedRoot = (Dictionary<string, object>)root["Deleted"];

                        // Ambil templates terhapus (Menggunakan key IDTemplate sesuai JSON baru)
                        if (deletedRoot.ContainsKey("templates") && deletedRoot["templates"] is ArrayList)
                        {
                            var delTempList = (ArrayList)deletedRoot["templates"];
                            foreach (Dictionary<string, object> delTemp in delTempList)
                            {
                                string deletedTemplateId = Convert.ToString(delTemp["IDTemplate"]);
                                RequireTemplateAccess(deletedTemplateId);
                                DataRow dtRow = dtDeletedTemplate.NewRow();
                                dtRow["C1"] = delTemp["IDTemplate"];
                                dtDeletedTemplate.Rows.Add(dtRow);
                            }
                        }

                        // Ambil versions terhapus (Menggunakan key IDTemplate & IDVersion sesuai JSON baru)
                        if (deletedRoot.ContainsKey("versions") && deletedRoot["versions"] is ArrayList)
                        {
                            var delVerList = (ArrayList)deletedRoot["versions"];
                            foreach (Dictionary<string, object> delVer in delVerList)
                            {
                                RequireTemplateAccess(Convert.ToString(delVer["IDTemplate"]));
                                RequireVersionAccess(Convert.ToString(delVer["IDVersion"]));
                                DataRow dvRow = dtDeletedVersion.NewRow();
                                dvRow["C1"] = delVer["IDTemplate"];
                                dvRow["C2"] = delVer["IDVersion"];
                                dtDeletedVersion.Rows.Add(dvRow);
                            }
                        }
                    }
                    #endregion

                }

                // Validate the in-memory parent map before calling SQL. Every submitted
                // Sub-section must point to a Section included in this same Save All payload.
                // This turns an opaque stored-procedure mapping error into a precise validation
                // error and prevents SQL from attempting a partially resolvable structure.
                var submittedRuntimeSections = new HashSet<string>(
                    dtSection.Rows.Cast<DataRow>().Select(r => Convert.ToString(r["C2"]).Trim()),
                    StringComparer.OrdinalIgnoreCase);
                var seenRuntimeSections = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (DataRow sectionRow in dtSection.Rows)
                {
                    string runtimeSectionId = Convert.ToString(sectionRow["C2"]).Trim();
                    if (runtimeSectionId == "" || !seenRuntimeSections.Add(runtimeSectionId))
                        throw new Exception("Save All blocked: duplicate or empty RuntimeSectionID '" + runtimeSectionId + "'.");
                }
                foreach (DataRow subSectionRow in dtSubSection.Rows)
                {
                    string runtimeSectionId = Convert.ToString(subSectionRow["C3"]).Trim();
                    if (!submittedRuntimeSections.Contains(runtimeSectionId))
                        throw new Exception("Save All blocked: Sub-section '" +
                            Convert.ToString(subSectionRow["C4"]) +
                            "' refers to RuntimeSectionID '" + runtimeSectionId +
                            "' that is not present in the submitted Section list.");
                }

                saveStage = "Execute spUTL_PIP_M_CheckListWOPM";
                using (var br = new WAL.BR.CF())
                {
                    DataTable dt = br.EQueryP("spUTL_PIP_M_CheckListWOPM", new SqlParameter[] 
                    {
                        new SqlParameter("@p_CompanyID", companyId),
                        new SqlParameter("@p_LocationID", locationId),
                        new SqlParameter("@p_dt_Template", dtTemplate),
                        new SqlParameter("@p_dt_Version", dtVersion),
                        new SqlParameter("@p_dt_Section", dtSection),
                        new SqlParameter("@p_dt_SubSection", dtSubSection),
                        new SqlParameter("@p_dt_Item", dtItem),
                        new SqlParameter("@p_dt_Group", dtGroup),
                        new SqlParameter("@p_dt_RepeatConfig", dtRepeatConfig),
                        new SqlParameter("@p_dt_RepeatField", dtRepeatField),
                        new SqlParameter("@p_dt_DelTemplate", dtDeletedTemplate),
                        new SqlParameter("@p_dt_DelVersion", dtDeletedVersion),
                        new SqlParameter("@p_UpdateUser", employeeID),
                        new SqlParameter("@p_IsPublished", (isPublished == "Y"))
                    }, true, true);

                    saveStage = "Process stored procedure result rows";
                    if (dt == null) throw new Exception("spUTL_PIP_M_CheckListWOPM returned a null DataTable.");
                    List<object> identityMap = new List<object>();
                    Dictionary<int, int> savedVersionIDs = new Dictionary<int, int>();

                    foreach (DataRow dr in dt.Rows)
                    {
                        string entity = dr["Entity"].ToString();
                        int runtimeID = Convert.ToInt32(dr["RuntimeID"]);
                        int savedID = Convert.ToInt32(dr["ID"]);
                        identityMap.Add(new { Entity = entity, RuntimeID = runtimeID, ID = savedID });
                        if (String.Equals(entity, "Version", StringComparison.OrdinalIgnoreCase))
                            savedVersionIDs[runtimeID] = savedID;
                    }

                    // Persist version-level Summary and Follow Up flags after the legacy TVP/SP save,
                    // keeping the existing stored procedure and table type compatible.
                    // Use a fresh CF instance and explicitly mark this as a parameterized SQL command,
                    // not a stored procedure call.
                    saveStage = "Persist version-level Summary/Follow Up flags";
                    using (var flagBr = new WAL.BR.CF())
                    {
                        foreach (Tuple<int, int, bool, bool> versionFlag in versionFlags)
                        {
                            int targetVersionID = versionFlag.Item1;
                            if (targetVersionID <= 0 && !savedVersionIDs.TryGetValue(versionFlag.Item2, out targetVersionID))
                                throw new Exception("Could not resolve the saved Version ID for version-level flags.");
                            if (targetVersionID > 0)
                            {
                                flagBr.EQueryP(@"UPDATE dbo.PIP_M_CheckListWOPM_Version
SET IsSummaryRequired=@IsSummaryRequired,
    IsFollowUpRequired=@IsFollowUpRequired
WHERE IDVersion=@IDVersion",
                                    new SqlParameter[] {
                                        new SqlParameter("@IsSummaryRequired", versionFlag.Item3),
                                        new SqlParameter("@IsFollowUpRequired", versionFlag.Item4),
                                        new SqlParameter("@IDVersion", targetVersionID)
                                    }, false, false);
                            }
                        }
                    }

                    // 3. Kembalikan data dalam bentuk objek anonim utama
                    return new
                    {
                        success = true,
                        message = "",
                        IdentityMap = identityMap
                    };

                }
            }
            catch (Exception ex)
            {
                bool isConcurrencyConflict =
                    ex is HttpException &&
                    ((HttpException)ex).GetHttpCode() == 409;

                return new
                {
                    success = false,
                    conflict = isConcurrencyConflict,
                    message = isConcurrencyConflict
                        ? "Template changed by another user. Reload the latest Template before saving."
                        : saveStage + ": " + ex.ToString()
                };
            }
        }
        [WebMethod(EnableSession = true)]
        public static object GetInspectionTypes(string sectionId)
        {
            RequireAllowedSection(sectionId);
            using (var br = new WAL.BR.CF())
            {
                DataTable dt = br.EQuery(@"
SELECT InspectionTypeCode, InspectionTypeName, SectionID, IsActive
FROM dbo.PIP_M_InspectionType
WHERE SectionID=@SectionID AND IsActive=1
ORDER BY InspectionTypeName",
                    "@SectionID=" + sectionId);
                var rows = dt.AsEnumerable().Select(row => new
                {
                    InspectionTypeCode = GF.GetString(row["InspectionTypeCode"]),
                    InspectionTypeName = GF.GetString(row["InspectionTypeName"]),
                    SectionID = GF.GetString(row["SectionID"])
                }).ToList();
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                return serializer.Serialize(rows);
            }
        }

        [WebMethod(EnableSession = true)]
        public static object GetInspectionTypeDetails(string inspectionTypeCode)
        {
            RequireMenuAccess(INSPEC_MENU_ID);
            inspectionTypeCode = (inspectionTypeCode ?? "").Trim().ToUpperInvariant();
            using (var accessBr = new WAL.BR.CF())
            {
                DataTable accessDt = accessBr.EQuery("SELECT TOP 1 SectionID FROM dbo.PIP_M_InspectionType WHERE InspectionTypeCode=@InspectionTypeCode AND IsActive=1", "@InspectionTypeCode=" + inspectionTypeCode);
                if (accessDt.Rows.Count == 0) return new JavaScriptSerializer().Serialize(new object[0]);
                RequireAllowedSection(GF.GetString(accessDt.Rows[0]["SectionID"]));
            }
            using (var br = new WAL.BR.CF())
            {
                DataTable dt = br.EQuery(@"
SELECT InspectionTypeDetailCode, InspectionTypeDetailName
FROM dbo.PIP_M_InspectionTypeDetail
WHERE InspectionTypeCode=@InspectionTypeCode AND IsActive=1
ORDER BY InspectionTypeDetailName, InspectionTypeDetailCode",
                    "@InspectionTypeCode=" + inspectionTypeCode);
                var rows = dt.AsEnumerable().Select(row => new
                {
                    InspectionTypeDetailCode = GF.GetString(row["InspectionTypeDetailCode"]),
                    InspectionTypeDetailName = GF.GetString(row["InspectionTypeDetailName"])
                }).ToList();
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                return serializer.Serialize(rows);
            }
        }

        [WebMethod(EnableSession = true)]
        public static object SaveTemplateName(string idTemplate, string templateName)
        {
            DataRow inspecUser = RequireMenuAccess(INSPEC_MENU_ID);
            string updateUser = SessionValue(inspecUser, "EmployeeID");

            int id;
            if (!Int32.TryParse(idTemplate, out id) || id <= 0)
                return new { success = false, message = "Invalid Template ID." };

            templateName = (templateName ?? "").Trim();
            if (templateName.Length == 0)
                return new { success = false, message = "Template Name is required." };
            if (templateName.Length > 200)
                return new { success = false, message = "Template Name maksimal 200 karakter." };

            // Enforce the same company/location and Section access as the Template Builder.
            // The Draft check is repeated inside the update transaction to prevent a
            // stale browser screen from renaming a Template after its Draft was removed.
            RequireTemplateAccess(id.ToString());

            using (var br = new WAL.BR.CF())
            {
                DataTable result = br.EQueryP(@"
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF NOT EXISTS (
    SELECT 1
    FROM dbo.PIP_M_CheckListWOPM WITH (UPDLOCK, HOLDLOCK)
    WHERE IDTemplate=@IDTemplate
)
BEGIN
    COMMIT TRANSACTION;
    SELECT CAST(0 AS bit) AS Success, 'Template was not found.' AS Message;
    RETURN;
END;

IF NOT EXISTS (
    SELECT 1
    FROM dbo.PIP_M_CheckListWOPM_Version WITH (UPDLOCK, HOLDLOCK)
    WHERE IDTemplate=@IDTemplate
      AND UPPER(ISNULL(Status,''))='DRAFT'
)
BEGIN
    COMMIT TRANSACTION;
    SELECT CAST(0 AS bit) AS Success,
           'Template Name can only be changed when the Template has a Draft Version.' AS Message;
    RETURN;
END;

UPDATE dbo.PIP_M_CheckListWOPM
SET TemplateName=@TemplateName,
    UpdateUser=@UpdateUser,
    UpdateDate=GETDATE()
WHERE IDTemplate=@IDTemplate;

COMMIT TRANSACTION;
SELECT CAST(1 AS bit) AS Success, '' AS Message;",
                    new SqlParameter[] {
                        new SqlParameter("@IDTemplate", id),
                        new SqlParameter("@TemplateName", SqlDbType.NVarChar, 200) { Value = templateName },
                        new SqlParameter("@UpdateUser", updateUser)
                    });

                if (result == null || result.Rows.Count == 0)
                    return new { success = false, message = "SaveTemplateName returned no result." };

                return new {
                    success = Convert.ToBoolean(result.Rows[0]["Success"]),
                    message = GF.GetString(result.Rows[0]["Message"])
                };
            }
        }

        [WebMethod(EnableSession = true)]
        public static object SaveTemplateMetadata(string idTemplate, string templateType, string inspectionTypeCode, string inspectionTypeDetailCode, string companyScope, string updateUser, string companyId, string locationId)
        {
            DataRow inspecUser = RequireMenuAccess(INSPEC_MENU_ID);
            updateUser = SessionValue(inspecUser, "EmployeeID");
            string sessionUserId = SessionValue(inspecUser, "UserID");
            companyId = SessionValue(inspecUser, "CompanyID");
            locationId = SessionValue(inspecUser, "LocationID");
            // A newly inserted Template has not received its initial
            // CompanyLocationList yet. Do not call RequireTemplateAccess here:
            // this method performs its own scoped lookup below and explicitly
            // permits an empty list so it can create the first assignment.
            int id;
            if (!Int32.TryParse(idTemplate, out id) || id <= 0)
                return new { success = false, message = "Save the template and its first version before saving these settings." };

            templateType = (templateType ?? "W").Trim().ToUpperInvariant();
            companyScope = (companyScope ?? "S").Trim().ToUpperInvariant();
            inspectionTypeCode = (inspectionTypeCode ?? "").Trim().ToUpperInvariant();
            inspectionTypeDetailCode = String.Join(";", (inspectionTypeDetailCode ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim().ToUpperInvariant()).Where(x => x.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase));

            if (templateType != "W" && templateType != "I")
                return new { success = false, message = "Invalid template type." };
            if (companyScope != "A" && companyScope != "S")
                return new { success = false, message = "Invalid company scope." };
            if (templateType == "I" && inspectionTypeCode.Length == 0)
                return new { success = false, message = "Inspection Type is required for an Inspection template." };
            if (templateType == "W")
            {
                inspectionTypeCode = "";
                inspectionTypeDetailCode = "";
            }
            if (inspectionTypeDetailCode.Length > 500)
                return new { success = false, message = "Inspection Detail selection is too long." };

            using (var br = new WAL.BR.CF())
            {
                DataTable dt = br.EQuery(@"
SELECT T.IDTemplate, T.SectionID,
       InspectionSectionID=I.SectionID
FROM dbo.PIP_M_CheckListWOPM T
LEFT JOIN dbo.PIP_M_InspectionType I
  ON I.InspectionTypeCode=@InspectionTypeCode AND I.IsActive=1
WHERE T.IDTemplate=@IDTemplate
  AND (
       EXISTS (SELECT 1 FROM dbo.SysWebUserCompanyLocation CurrentPermission
               WHERE CurrentPermission.AppID='INSPEC' AND CurrentPermission.UserID=@UserID
                 AND CurrentPermission.CompanyID=@CompanyID
                 AND CurrentPermission.LocationID=@LocationID)
       OR EXISTS (SELECT 1 FROM dbo.F_SelectOneLogin('INSPEC', @EmployeeID, '') LoginCompany
                  WHERE LoginCompany.CompanyID=@CompanyID
                    AND LoginCompany.LocationID=@LocationID)
  )
  AND
  (
       ISNULL(T.CompanyScope,'S')='A'
       OR (';' + ISNULL(T.CompanyLocationList, '') + ';' LIKE '%;' + @CompanyID + @LocationID + ';%')
       -- A brand-new template has no scope row yet; allow this first metadata save
       -- to create the initial Selected Company / Location assignment below.
       OR ISNULL(T.CompanyLocationList,'')=''
  )",
                    "@IDTemplate=" + id + GF.Str2 +
                    "@InspectionTypeCode=" + inspectionTypeCode + GF.Str2 +
                    "@InspectionTypeDetailCode=" + inspectionTypeDetailCode + GF.Str2 +
                    "@CompanyID=" + companyId + GF.Str2 + "@LocationID=" + locationId + GF.Str2 +
                    "@UpdateUser=" + updateUser + GF.Str2 + "@EmployeeID=" + updateUser + GF.Str2 + "@UserID=" + sessionUserId);
                if (dt.Rows.Count == 0)
                    return new { success = false, message = "Template was not found." };

                DataRow row = dt.Rows[0];
                // The lookup above has already enforced the caller's active
                // company/location permission and either existing scope access
                // or the empty-scope first-save case. Still enforce Section access.
                RequireAllowedSection(GF.GetString(row["SectionID"]));
                if (templateType == "I" &&
                    (row["InspectionSectionID"] == DBNull.Value ||
                     !String.Equals(GF.GetString(row["SectionID"]), GF.GetString(row["InspectionSectionID"]), StringComparison.OrdinalIgnoreCase)))
                    return new { success = false, message = "Inspection Type must belong to the same Section as the selected root." };
                if (templateType == "I" && inspectionTypeDetailCode.Length > 0)
                {
                    DataTable invalidDetails = br.EQueryP(@"
SELECT X.val
FROM dbo.SplitStringConvertToTable(@InspectionTypeDetailCode, ';') X
LEFT JOIN dbo.PIP_M_InspectionTypeDetail D
  ON D.InspectionTypeCode=@InspectionTypeCode
 AND D.InspectionTypeDetailCode=LTRIM(RTRIM(X.val))
 AND D.IsActive=1
WHERE LTRIM(RTRIM(X.val))<>'' AND D.InspectionTypeDetailCode IS NULL",
                        new SqlParameter[] {
                            new SqlParameter("@InspectionTypeCode", inspectionTypeCode),
                            new SqlParameter("@InspectionTypeDetailCode", inspectionTypeDetailCode)
                        });
                    if (invalidDetails.Rows.Count > 0)
                        return new { success = false, message = "Setiap Inspection Detail harus aktif dan termasuk Inspection Type yang dipilih." };
                }

                br.EQuery(@"
SET XACT_ABORT ON;
BEGIN TRANSACTION;
/* Normalize legacy employee assignments: EmployeeList uses semicolon delimiters only. */
UPDATE dbo.PIP_M_CheckListWOPM
SET EmployeeList=REPLACE(ISNULL(EmployeeList,''),':',';')
WHERE IDTemplate=@IDTemplate AND EmployeeList LIKE '%:%';

UPDATE dbo.PIP_M_CheckListWOPM
SET TemplateType=@TemplateType,
    InspectionTypeCode=@InspectionTypeCode,
    InspectionTypeDetailCode=@InspectionTypeDetailCode,
    CompanyScope=@CompanyScope,
    UpdateUser=@UpdateUser,
    UpdateDate=GETDATE()
WHERE IDTemplate=@IDTemplate;

IF @CompanyScope='S'
AND (';' + ISNULL((SELECT CompanyLocationList FROM dbo.PIP_M_CheckListWOPM WHERE IDTemplate=@IDTemplate),'') + ';' NOT LIKE '%;' + @CompanyID + @LocationID + ';%')
BEGIN
 UPDATE dbo.PIP_M_CheckListWOPM
 SET CompanyLocationList=CASE WHEN ISNULL(CompanyLocationList,'')='' THEN @CompanyID+@LocationID ELSE CompanyLocationList+';'+@CompanyID+@LocationID END
 WHERE IDTemplate=@IDTemplate;
END;

/* PM/WO templates do not retain Inspection employee assignments. */
IF @TemplateType='W' UPDATE dbo.PIP_M_CheckListWOPM SET EmployeeList='' WHERE IDTemplate=@IDTemplate;
IF @CompanyScope='S' AND @TemplateType='I'
BEGIN
 UPDATE T SET EmployeeList=ISNULL(STUFF((
  SELECT ';'+X.val FROM dbo.SplitStringConvertToTable(ISNULL(T.EmployeeList,''),';') X
  JOIN dbo.M_HRD_Employee E ON E.EmployeeID=X.val
  WHERE (';'+ISNULL(T.CompanyLocationList,'')+';' LIKE '%;'+E.CompanyID+E.LocationID+';%')
  FOR XML PATH(''),TYPE).value('.','varchar(8000)'),1,1,''),'')
 FROM dbo.PIP_M_CheckListWOPM T
 WHERE T.IDTemplate=@IDTemplate
   AND ISNULL(T.EmployeeList,'')<>';';
END;
COMMIT TRANSACTION;",
                    "@TemplateType=" + templateType + GF.Str2 +
                    "@InspectionTypeCode=" + inspectionTypeCode + GF.Str2 +
                    "@InspectionTypeDetailCode=" + inspectionTypeDetailCode + GF.Str2 +
                    "@CompanyScope=" + companyScope + GF.Str2 +
                    "@UpdateUser=" + updateUser + GF.Str2 +
                    "@IDTemplate=" + id + GF.Str2 +
                    "@CompanyID=" + companyId + GF.Str2 +
                    "@LocationID=" + locationId);
                return new { success = true, message = "" };
            }
        }

        [WebMethod(EnableSession = true)]
        public static object GetTemplateCompanyLocations(string idTemplate, string companyId, string locationId, string userId)
        {
            DataRow inspecUser = RequireMenuAccess(INSPEC_MENU_ID);
            companyId = SessionValue(inspecUser, "CompanyID");
            locationId = SessionValue(inspecUser, "LocationID");
            userId = SessionValue(inspecUser, "UserID");
            string employeeId = SessionValue(inspecUser, "EmployeeID");
            if (Convert.ToInt32(idTemplate) > 0) RequireTemplateAccess(idTemplate);
            int id;
            if (!Int32.TryParse(idTemplate, out id))
                id = 0;
            using (var br = new WAL.BR.CF())
            {
                DataTable dt = br.EQuery(@"
SELECT L.CompanyID, L.LocationID, L.CompanyName, L.LocationName,
       IsAssigned=CAST(CASE
           WHEN T.IDTemplate IS NOT NULL AND (';' + ISNULL(T.CompanyLocationList, '') + ';' LIKE '%;' + L.CompanyID + L.LocationID + ';%') THEN 1
           WHEN @IDTemplate<=0 AND L.CompanyID=@CompanyID AND L.LocationID=@LocationID THEN 1
           ELSE 0 END AS BIT)
FROM
(
    SELECT swc.CompanyID, swl.LocationID, swc.CompanyName, swl.LocationName
    FROM dbo.SysWebLocation swl
     JOIN dbo.SysWebCompany swc ON swc.CompanyID=swl.CompanyID
     WHERE swc.IsActive=1 AND swl.IsActive=1
       AND (
           EXISTS (SELECT 1 FROM dbo.SysWebUserCompanyLocation perm
                   WHERE perm.CompanyID=swl.CompanyID AND perm.LocationID=swl.LocationID
                     AND perm.UserID=@UserID AND perm.AppID='INSPEC')
           OR EXISTS (SELECT 1 FROM dbo.F_SelectOneLogin('INSPEC', @EmployeeID, '') LoginCompany
                      WHERE LoginCompany.CompanyID=swl.CompanyID
                        AND LoginCompany.LocationID=swl.LocationID)
       )
) L
LEFT JOIN dbo.PIP_M_CheckListWOPM T ON T.IDTemplate=@IDTemplate
WHERE (
     EXISTS (SELECT 1 FROM dbo.SysWebUserCompanyLocation CurrentPermission
             WHERE CurrentPermission.AppID='INSPEC' AND CurrentPermission.UserID=@UserID
               AND CurrentPermission.CompanyID=@CompanyID AND CurrentPermission.LocationID=@LocationID)
     OR EXISTS (SELECT 1 FROM dbo.F_SelectOneLogin('INSPEC', @EmployeeID, '') LoginCompany
                WHERE LoginCompany.CompanyID=@CompanyID AND LoginCompany.LocationID=@LocationID)
 )
AND
(
    @IDTemplate<=0
    OR EXISTS
    (
        SELECT 1 FROM dbo.PIP_M_CheckListWOPM T
        WHERE T.IDTemplate=@IDTemplate
          AND (ISNULL(T.CompanyScope,'S')='A' OR (';' + ISNULL(T.CompanyLocationList, '') + ';' LIKE '%;' + @CompanyID + @LocationID + ';%'))
    )
)
ORDER BY L.CompanyID, L.LocationID",
                    "@IDTemplate=" + id + GF.Str2 +
                    "@CompanyID=" + companyId + GF.Str2 + "@LocationID=" + locationId + GF.Str2 + "@UserID=" + userId + GF.Str2 + "@EmployeeID=" + employeeId);
                var rows = dt.AsEnumerable().Select(row => new
                {
                    CompanyID = GF.GetString(row["CompanyID"]),
                    LocationID = GF.GetString(row["LocationID"]),
                    CompanyName = GF.GetString(row["CompanyName"]),
                    LocationName = GF.GetString(row["LocationName"]),
                    IsAssigned = Convert.ToBoolean(row["IsAssigned"])
                }).ToList();
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                return serializer.Serialize(rows);
            }
        }

        [WebMethod(EnableSession = true)]
        public static object SetTemplateCompanyLocation(string idTemplate, string companyId, string locationId, string action, string updateUser, string currentCompanyId, string currentLocationId)
        {
            DataRow inspecUser = RequireMenuAccess(INSPEC_MENU_ID);
            updateUser = SessionValue(inspecUser, "EmployeeID");
            string sessionUserId = SessionValue(inspecUser, "UserID");
            currentCompanyId = SessionValue(inspecUser, "CompanyID");
            currentLocationId = SessionValue(inspecUser, "LocationID");
            RequireTemplateAccess(idTemplate);
            int id;
            if (!Int32.TryParse(idTemplate, out id) || id <= 0)
                return new { success = false, message = "Save the template before assigning company/location." };
            action = (action ?? "").Trim().ToUpperInvariant();
            if (action != "ADD" && action != "REMOVE")
                return new { success = false, message = "Invalid action." };

            using (var br = new WAL.BR.CF())
            {
                DataTable dt = br.EQuery(@"
SELECT T.CompanyScope
FROM dbo.PIP_M_CheckListWOPM T
WHERE T.IDTemplate=@IDTemplate
  AND (
       EXISTS (SELECT 1 FROM dbo.SysWebUserCompanyLocation CurrentPermission
               WHERE CurrentPermission.AppID='INSPEC' AND CurrentPermission.UserID=@UserID
                 AND CurrentPermission.CompanyID=@CurrentCompanyID
                 AND CurrentPermission.LocationID=@CurrentLocationID)
       OR EXISTS (SELECT 1 FROM dbo.F_SelectOneLogin('INSPEC', @EmployeeID, '') LoginCompany
                  WHERE LoginCompany.CompanyID=@CurrentCompanyID
                    AND LoginCompany.LocationID=@CurrentLocationID)
  )
  AND (ISNULL(T.CompanyScope,'S')='A' OR (';' + ISNULL(T.CompanyLocationList, '') + ';' LIKE '%;' + @CurrentCompanyID + @CurrentLocationID + ';%'))",
                    "@IDTemplate=" + id + GF.Str2 +
                    "@UpdateUser=" + updateUser + GF.Str2 +
                    "@CurrentCompanyID=" + currentCompanyId + GF.Str2 +
                    "@CurrentLocationID=" + currentLocationId + GF.Str2 + "@EmployeeID=" + updateUser + GF.Str2 + "@UserID=" + sessionUserId);
                if (dt.Rows.Count == 0)
                    return new { success = false, message = "Template was not found." };
                if (GF.GetString(dt.Rows[0]["CompanyScope"]) == "A")
                    return new { success = false, message = "Change the template to Selected Company before editing company/location assignments." };

                if (action == "ADD")
                {
                    br.EQuery(@"
IF NOT EXISTS
(
    SELECT 1
    FROM dbo.SysWebLocation swl
     JOIN dbo.SysWebCompany swc ON swc.CompanyID=swl.CompanyID
     WHERE swc.IsActive=1 AND swl.IsActive=1
       AND swl.CompanyID=@CompanyID AND swl.LocationID=@LocationID
       AND (
           EXISTS (SELECT 1 FROM dbo.SysWebUserCompanyLocation perm
                   WHERE perm.CompanyID=swl.CompanyID AND perm.LocationID=swl.LocationID
                     AND perm.UserID=@UserID AND perm.AppID='INSPEC')
           OR EXISTS (SELECT 1 FROM dbo.F_SelectOneLogin('INSPEC', @EmployeeID, '') LoginCompany
                      WHERE LoginCompany.CompanyID=swl.CompanyID
                        AND LoginCompany.LocationID=swl.LocationID)
       )
)
    RAISERROR('The company/location is inactive or you do not have INSPEC permission for it.',16,1);
IF (';' + ISNULL((SELECT CompanyLocationList FROM dbo.PIP_M_CheckListWOPM WHERE IDTemplate=@IDTemplate),'') + ';' NOT LIKE '%;' + @CompanyID + @LocationID + ';%')
 UPDATE dbo.PIP_M_CheckListWOPM SET CompanyLocationList=CASE WHEN ISNULL(CompanyLocationList,'')='' THEN @CompanyID+@LocationID ELSE CompanyLocationList+';'+@CompanyID+@LocationID END WHERE IDTemplate=@IDTemplate",
                        "@IDTemplate=" + id + GF.Str2 +
                        "@CompanyID=" + companyId + GF.Str2 +
                        "@LocationID=" + locationId + GF.Str2 +
                        "@UpdateUser=" + updateUser + GF.Str2 + "@EmployeeID=" + updateUser + GF.Str2 + "@UserID=" + sessionUserId);
                }
                else
                {
                    DataTable scopeCount = br.EQuery(@"
SELECT COUNT(*) Total
FROM dbo.SplitStringConvertToTable((SELECT ISNULL(CompanyLocationList,'') FROM dbo.PIP_M_CheckListWOPM WHERE IDTemplate=@IDTemplate), ';')",
                        "@IDTemplate=" + id);
                    if (Convert.ToInt32(scopeCount.Rows[0]["Total"]) <= 1)
                        return new { success = false, message = "Selected Company requires at least one company/location assignment." };

                    br.EQuery(@"
SET XACT_ABORT ON;
BEGIN TRANSACTION;
UPDATE T
SET EmployeeList=CASE WHEN ISNULL(T.EmployeeList,'')=';' THEN ';' ELSE ISNULL(STUFF((SELECT ';'+X.val FROM dbo.SplitStringConvertToTable(ISNULL(T.EmployeeList,''),';') X
 WHERE NOT EXISTS (SELECT 1 FROM dbo.M_HRD_Employee E WHERE E.EmployeeID=X.val AND E.CompanyID=@CompanyID AND E.LocationID=@LocationID)
 FOR XML PATH(''),TYPE).value('.','varchar(8000)'),1,1,''),'') END,
 CompanyLocationList=ISNULL(STUFF((SELECT ';'+X.val FROM dbo.SplitStringConvertToTable(ISNULL(T.CompanyLocationList,''),';') X
 WHERE X.val<>@CompanyID+@LocationID FOR XML PATH(''),TYPE).value('.','varchar(8000)'),1,1,''),'')
FROM dbo.PIP_M_CheckListWOPM T WHERE T.IDTemplate=@IDTemplate;
COMMIT TRANSACTION;",
                        "@IDTemplate=" + id + GF.Str2 +
                        "@CompanyID=" + companyId + GF.Str2 +
                        "@LocationID=" + locationId);
                }
                return new { success = true, message = "" };
            }
        }

        [WebMethod(EnableSession = true)]
        public static object SetTemplateAllEmployees(string idTemplate, string updateUser, string companyId, string locationId)
        {
            DataRow inspecUser = RequireMenuAccess(INSPEC_MENU_ID);
            updateUser = SessionValue(inspecUser, "EmployeeID");
            companyId = SessionValue(inspecUser, "CompanyID");
            locationId = SessionValue(inspecUser, "LocationID");
            RequireTemplateAccess(idTemplate);
            int id;
            if (!Int32.TryParse(idTemplate, out id) || id <= 0)
                return new { success = false, message = "Save the template before assigning employees." };

            using (var br = new WAL.BR.CF())
            {
                DataTable scope = br.EQuery(@"
SELECT 1
FROM dbo.PIP_M_CheckListWOPM T
WHERE T.IDTemplate=@IDTemplate
  AND T.TemplateType='I'
  AND (ISNULL(T.CompanyScope,'S')='A'
       OR (';' + ISNULL(T.CompanyLocationList,'') + ';' LIKE '%;' + @CurrentCompanyID + @CurrentLocationID + ';%'))",
                    "@IDTemplate=" + id + GF.Str2 +
                    "@CurrentCompanyID=" + companyId + GF.Str2 +
                    "@CurrentLocationID=" + locationId);
                if (scope.Rows.Count == 0)
                    return new { success = false, message = "Inspection template is not assigned to this company/location." };

                br.EQuery(@"
UPDATE dbo.PIP_M_CheckListWOPM
SET EmployeeList='', UpdateUser=@UpdateUser, UpdateDate=GETDATE()
WHERE IDTemplate=@IDTemplate AND TemplateType='I'",
                    "@IDTemplate=" + id + GF.Str2 +
                    "@UpdateUser=" + updateUser);
                return new { success = true, message = "" };
            }
        }

        [WebMethod(EnableSession = true)]
        public static object SoftDeleteTemplate(string idTemplate)
        {
            DataRow inspecUser = RequireMenuAccess(INSPEC_MENU_ID);
            string employeeId = SessionValue(inspecUser, "EmployeeID");
            string companyId = SessionValue(inspecUser, "CompanyID");
            string locationId = SessionValue(inspecUser, "LocationID");
            int id;
            if (!Int32.TryParse(idTemplate, out id) || id <= 0)
                return new { success = false, message = "Invalid template ID." };
            RequireTemplateAccess(id.ToString());
            using (var br = new WAL.BR.CF())
            {
                DataTable result = br.EQueryP(@"
SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT 1 FROM dbo.PIP_M_CheckListWOPM WITH (UPDLOCK,HOLDLOCK)
    WHERE IDTemplate=@IDTemplate
)
BEGIN
    ROLLBACK TRANSACTION;
    RAISERROR('Template was not found.',16,1);
    RETURN;
END;
IF EXISTS (
    SELECT 1 FROM dbo.PIP_M_CheckListWOPM_Version WITH (UPDLOCK,HOLDLOCK)
    WHERE IDTemplate=@IDTemplate AND Status='Active'
)
BEGIN
    ROLLBACK TRANSACTION;
    RAISERROR('Template cannot be deactivated while it has an Active version.',16,1);
    RETURN;
END;
UPDATE dbo.PIP_M_CheckListWOPM
SET IsActive=0, UpdateUser=@UpdateUser, UpdateDate=GETDATE()
WHERE IDTemplate=@IDTemplate;
COMMIT TRANSACTION;
SELECT CAST(1 AS BIT) Success;",
                    new SqlParameter[] {
                        new SqlParameter("@IDTemplate", id),
                        new SqlParameter("@UpdateUser", employeeId)
                    });
                return new { success = true, message = "Template berhasil dinonaktifkan." };
            }
        }

        [WebMethod(EnableSession = true)]
        public static object RevertTemplateVersionToDraft(string idTemplate, string idVersion)
        {
            DataRow inspecUser = RequireMenuAccess(INSPEC_MENU_ID);
            string employeeId = SessionValue(inspecUser, "EmployeeID");
            int templateId, versionId;
            if (!Int32.TryParse(idTemplate, out templateId) || templateId <= 0 ||
                !Int32.TryParse(idVersion, out versionId) || versionId <= 0)
                return new { success = false, message = "Invalid template/version ID." };
            RequireTemplateAccess(templateId.ToString());
            RequireVersionAccess(versionId.ToString());
            using (var br = new WAL.BR.CF())
            {
                DataTable owner = br.EQueryP(@"
SELECT T.IDTemplate, T.TemplateNo, T.TemplateType, V.Version, V.Status
FROM dbo.PIP_M_CheckListWOPM T
JOIN dbo.PIP_M_CheckListWOPM_Version V ON V.IDTemplate=T.IDTemplate
WHERE T.IDTemplate=@IDTemplate AND V.IDVersion=@IDVersion",
                    new SqlParameter[] {
                        new SqlParameter("@IDTemplate", templateId),
                        new SqlParameter("@IDVersion", versionId)
                    });
                if (owner.Rows.Count == 0)
                    return new { success = false, message = "Version tidak ditemukan pada template tersebut." };
                if (!String.Equals(GF.GetString(owner.Rows[0]["Status"]), "Active", StringComparison.OrdinalIgnoreCase) &&
                    !String.Equals(GF.GetString(owner.Rows[0]["Status"]), "Archieved", StringComparison.OrdinalIgnoreCase))
                    return new { success = false, message = "Hanya version Active/Archived yang dapat dikembalikan ke Draft." };
                DataRow row = owner.Rows[0];
                br.EQueryP(@"
SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF EXISTS (
    SELECT 1
    FROM dbo.PIP_T_Inspection I WITH (UPDLOCK,HOLDLOCK)
    JOIN dbo.PIP_M_CheckListWOPM T
      ON T.IDTemplate=@IDTemplate AND T.TemplateType='I'
    WHERE I.IDTemplate=@IDTemplate AND I.IDVersion=@IDVersion AND I.IsActive=1
)
BEGIN
    ROLLBACK TRANSACTION;
    RAISERROR('Version sudah digunakan pada Inspection dan tidak dapat dikembalikan ke Draft.',16,1);
    RETURN;
END;
IF EXISTS (
    SELECT 1
    FROM dbo.PIP_T_WO W WITH (UPDLOCK,HOLDLOCK)
    WHERE LTRIM(RTRIM(CONVERT(VARCHAR(100), W.TemplateWOPM))) IN
          (@TemplateNo, CONVERT(VARCHAR(20), @IDTemplate))
      AND LTRIM(RTRIM(CONVERT(VARCHAR(50), W.TemplateVersion)))=@TemplateVersion AND W.IsDelete=0
)
BEGIN
    ROLLBACK TRANSACTION;
    RAISERROR('Version sudah digunakan pada Work Order dan tidak dapat dikembalikan ke Draft.',16,1);
    RETURN;
END;
UPDATE dbo.PIP_M_CheckListWOPM_Version
SET Status='Draft', EffectiveDate=NULL
WHERE IDTemplate=@IDTemplate AND IDVersion=@IDVersion
  AND Status IN ('Active','Archieved');
IF @@ROWCOUNT=0
BEGIN
    ROLLBACK TRANSACTION;
    RAISERROR('Version status changed. Refresh the template and try again.',16,1);
    RETURN;
END;
COMMIT TRANSACTION;",
                    new SqlParameter[] {
                        new SqlParameter("@IDTemplate", templateId),
                        new SqlParameter("@IDVersion", versionId),
                        new SqlParameter("@TemplateNo", GF.GetString(row["TemplateNo"])),
                        new SqlParameter("@TemplateVersion", GF.GetString(row["Version"]))
                    }, false, false);
                return new { success = true, message = "Version berhasil dikembalikan ke Draft." };
            }
        }

        [WebMethod(EnableSession = true)]
        public static object GetTemplateEmployees(string idTemplate, string sectionId, string companyId, string locationId, string userId)
        {
            DataRow inspecUser = RequireMenuAccess(INSPEC_MENU_ID);
            companyId = SessionValue(inspecUser, "CompanyID");
            locationId = SessionValue(inspecUser, "LocationID");
            userId = SessionValue(inspecUser, "UserID");
            RequireTemplateAccess(idTemplate);
            using (var sectionBr = new WAL.BR.CF())
            {
                DataTable sectionDt = sectionBr.EQuery("SELECT SectionID FROM dbo.PIP_M_CheckListWOPM WHERE IDTemplate=@IDTemplate", "@IDTemplate=" + idTemplate);
                if (sectionDt.Rows.Count == 0) throw new HttpException(404, "Template was not found.");
                sectionId = GF.GetString(sectionDt.Rows[0]["SectionID"]);
            }
            RequireAllowedSection(sectionId);
            int id;
            if (!Int32.TryParse(idTemplate, out id))
                id = 0;
            using (var br = new WAL.BR.CF())
            {
                DataTable dt = br.EQuery(@"
SELECT E.EmployeeID, E.Name, E.CompanyID, E.LocationID,
       IsAssigned=CAST(CASE WHEN ISNULL(T.EmployeeList,'')='' OR (';' + REPLACE(ISNULL(T.EmployeeList,''),':',';') + ';' LIKE '%;' + E.EmployeeID + ';%') THEN 1 ELSE 0 END AS BIT), swc.BuildingName
FROM dbo.M_HRD_Employee E JOIN SysWebCompany swc ON swc.CompanyID=E.CompanyID
JOIN dbo.PIP_M_CheckListWOPM T ON T.IDTemplate=@IDTemplate

WHERE E.SectionID=T.SectionID
  AND E.SectionID=@SectionID
  AND T.TemplateType='I'
  AND ISNULL(E.TerminationDate,'')=''
  AND (
       EXISTS (SELECT 1 FROM dbo.SysWebUserCompanyLocation CurrentPermission
               WHERE CurrentPermission.AppID='INSPEC' AND CurrentPermission.UserID=(SELECT TOP 1 SU.UserID FROM dbo.SysWebUser SU WHERE SU.employeeid=e.EmployeeID)
                 AND CurrentPermission.CompanyID=@CurrentCompanyID
                 AND CurrentPermission.LocationID=@CurrentLocationID)
       OR EXISTS (SELECT 1 FROM dbo.F_SelectOneLogin('INSPEC', e.EmployeeID, '') LoginCompany
                  WHERE LoginCompany.CompanyID=@CurrentCompanyID
                    AND LoginCompany.LocationID=@CurrentLocationID)
  )

  AND (ISNULL(T.CompanyScope,'S')='A' OR (';' + ISNULL(T.CompanyLocationList, '') + ';' LIKE '%;' + @CurrentCompanyID + @CurrentLocationID + ';%'))
ORDER BY E.CompanyID, E.LocationID, E.EmployeeID",
                    "@IDTemplate=" + id + GF.Str2 +
                    "@SectionID=" + sectionId + GF.Str2 +
                    "@CurrentCompanyID=" + companyId + GF.Str2 +
                    "@CurrentLocationID=" + locationId + GF.Str2 + "@UserID=" + userId);
                var rows = dt.AsEnumerable().Select(row => new
                {
                    EmployeeID = GF.GetString(row["EmployeeID"]),
                    Name = GF.GetString(row["Name"]),
                    CompanyID = GF.GetString(row["CompanyID"]),
                    LocationID = GF.GetString(row["LocationID"]),
                    IsAssigned = Convert.ToBoolean(row["IsAssigned"])
                }).ToList();
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                return serializer.Serialize(rows);
            }
        }

        [WebMethod(EnableSession = true)]
        public static object SetTemplateEmployeeAssignment(string idTemplate, string employeeId, string action, string updateUser, string companyId, string locationId)
        {
            DataRow inspecUser = RequireMenuAccess(INSPEC_MENU_ID);
            updateUser = SessionValue(inspecUser, "EmployeeID");
            companyId = SessionValue(inspecUser, "CompanyID");
            locationId = SessionValue(inspecUser, "LocationID");
            RequireTemplateAccess(idTemplate);
            int id;
            if (!Int32.TryParse(idTemplate, out id) || id <= 0)
                return new { success = false, message = "Save the template before assigning employees." };
            action = (action ?? "").Trim().ToUpperInvariant();
            if (action != "ADD" && action != "REMOVE")
                return new { success = false, message = "Invalid action." };

            using (var br = new WAL.BR.CF())
            {
                DataTable dt = br.EQuery(@"
SELECT T.TemplateType, T.CompanyScope, T.SectionID,
       E.EmployeeID, E.SectionID EmployeeSectionID, E.CompanyID, E.LocationID EmployeeLocationID
FROM dbo.PIP_M_CheckListWOPM T
JOIN dbo.M_HRD_Employee E ON E.EmployeeID=@EmployeeID
WHERE T.IDTemplate=@IDTemplate
  AND E.SectionID=T.SectionID
  AND ISNULL(E.TerminationDate,'')=''
  AND (
       EXISTS (SELECT 1 FROM dbo.SysWebUserCompanyLocation CurrentPermission
               WHERE CurrentPermission.AppID='INSPEC' AND CurrentPermission.UserID=(SELECT TOP 1 SU.UserID FROM dbo.SysWebUser SU WHERE SU.employeeid=E.EmployeeID)
                 AND CurrentPermission.CompanyID=@CurrentCompanyID
                 AND CurrentPermission.LocationID=@CurrentLocationID)
       OR EXISTS (SELECT 1 FROM dbo.F_SelectOneLogin('INSPEC', E.EmployeeID, '') LoginCompany
                  WHERE LoginCompany.CompanyID=@CurrentCompanyID
                    AND LoginCompany.LocationID=@CurrentLocationID)
  )
  AND (ISNULL(T.CompanyScope,'S')='A' OR (';' + ISNULL(T.CompanyLocationList, '') + ';' LIKE '%;' + @CurrentCompanyID + @CurrentLocationID + ';%'))",
                    "@IDTemplate=" + id + GF.Str2 +
                    "@EmployeeID=" + employeeId + GF.Str2 +
                    "@UpdateUser=" + updateUser + GF.Str2 +
                    "@CurrentCompanyID=" + companyId + GF.Str2 +
                    "@CurrentLocationID=" + locationId);
                if (dt.Rows.Count == 0)
                    return new { success = false, message = "Template or employee was not found." };

                DataRow row = dt.Rows[0];
                if (GF.GetString(row["TemplateType"]) != "I")
                    return new { success = false, message = "Employee assignment is only available for Inspection templates." };
                if (!String.Equals(GF.GetString(row["SectionID"]), GF.GetString(row["EmployeeSectionID"]), StringComparison.OrdinalIgnoreCase))
                    return new { success = false, message = "Employee SectionID does not match the template." };
                // Eligibility is based on the selected company/location context and employee access,
                // not necessarily the employee's home company/location. The query above already validates
                // that the selected context is within this template's scope.

                br.EQuery(@"
SET XACT_ABORT ON;
BEGIN TRANSACTION;
/* Repair legacy colon-separated values before any ADD/REMOVE operation. */
UPDATE dbo.PIP_M_CheckListWOPM
SET EmployeeList=REPLACE(ISNULL(EmployeeList,''),':',';')
WHERE IDTemplate=@IDTemplate AND EmployeeList LIKE '%:%';

DECLARE @CurrentEmployeeList VARCHAR(8000);
SELECT @CurrentEmployeeList=ISNULL(EmployeeList,'')
FROM dbo.PIP_M_CheckListWOPM WITH (UPDLOCK,HOLDLOCK)
WHERE IDTemplate=@IDTemplate;

IF @CurrentEmployeeList IS NULL
BEGIN
    ROLLBACK TRANSACTION;
    RAISERROR('Template was not found.',16,1);
    RETURN;
END;

/* An explicit ';' value represents no assigned employees. Empty string remains ALL eligible employees. */

IF @Action='REMOVE'
BEGIN
    /* Empty means all eligible employees. Materialize that set before removing one employee. */
    IF @CurrentEmployeeList=''
    BEGIN
        UPDATE T
        SET EmployeeList=CASE WHEN ISNULL(STUFF((
            SELECT ';'+E.EmployeeID
            FROM dbo.M_HRD_Employee E
            WHERE E.SectionID=T.SectionID
              AND ISNULL(E.TerminationDate,'')=''
                          AND (
               EXISTS (SELECT 1 FROM dbo.SysWebUserCompanyLocation CurrentPermission
                       WHERE CurrentPermission.AppID='INSPEC' AND CurrentPermission.UserID=(SELECT TOP 1 SU.UserID FROM dbo.SysWebUser SU WHERE SU.employeeid=E.EmployeeID)
                         AND CurrentPermission.CompanyID=@CurrentCompanyID
                         AND CurrentPermission.LocationID=@CurrentLocationID)
               OR EXISTS (SELECT 1 FROM dbo.F_SelectOneLogin('INSPEC', E.EmployeeID, '') LoginCompany
                          WHERE LoginCompany.CompanyID=@CurrentCompanyID
                            AND LoginCompany.LocationID=@CurrentLocationID)
           )
              AND (ISNULL(T.CompanyScope,'S')='A'
                   OR (';' + ISNULL(T.CompanyLocationList,'') + ';' LIKE '%;' + @CurrentCompanyID + @CurrentLocationID + ';%'))
              AND E.EmployeeID<>@EmployeeID
            ORDER BY E.EmployeeID
            FOR XML PATH(''),TYPE).value('.','varchar(8000)'),1,1,''),'')='' THEN ';' ELSE STUFF((
            SELECT ';'+E.EmployeeID
            FROM dbo.M_HRD_Employee E
            WHERE E.SectionID=T.SectionID
              AND ISNULL(E.TerminationDate,'')=''
                          AND (
               EXISTS (SELECT 1 FROM dbo.SysWebUserCompanyLocation CurrentPermission
                       WHERE CurrentPermission.AppID='INSPEC' AND CurrentPermission.UserID=(SELECT TOP 1 SU.UserID FROM dbo.SysWebUser SU WHERE SU.employeeid=E.EmployeeID)
                         AND CurrentPermission.CompanyID=@CurrentCompanyID
                         AND CurrentPermission.LocationID=@CurrentLocationID)
               OR EXISTS (SELECT 1 FROM dbo.F_SelectOneLogin('INSPEC', E.EmployeeID, '') LoginCompany
                          WHERE LoginCompany.CompanyID=@CurrentCompanyID
                            AND LoginCompany.LocationID=@CurrentLocationID)
           )
              AND (ISNULL(T.CompanyScope,'S')='A'
                   OR (';' + ISNULL(T.CompanyLocationList,'') + ';' LIKE '%;' + @CurrentCompanyID + @CurrentLocationID + ';%'))
              AND E.EmployeeID<>@EmployeeID
            ORDER BY E.EmployeeID
            FOR XML PATH(''),TYPE).value('.','varchar(8000)'),1,1,'')
        END
        FROM dbo.PIP_M_CheckListWOPM T
        WHERE T.IDTemplate=@IDTemplate;
    END
    ELSE
    BEGIN
        UPDATE T
        SET EmployeeList=CASE WHEN ISNULL(STUFF((
            SELECT ';'+X.val
            FROM dbo.SplitStringConvertToTable(ISNULL(T.EmployeeList,''),';') X
            WHERE X.val<>@EmployeeID
            FOR XML PATH(''),TYPE).value('.','varchar(8000)'),1,1,''),'')='' THEN ';' ELSE STUFF((
            SELECT ';'+X.val
            FROM dbo.SplitStringConvertToTable(ISNULL(T.EmployeeList,''),';') X
            WHERE X.val<>@EmployeeID
            FOR XML PATH(''),TYPE).value('.','varchar(8000)'),1,1,'')
        END
        FROM dbo.PIP_M_CheckListWOPM T WHERE T.IDTemplate=@IDTemplate;
    END
END
ELSE
BEGIN
    /* ';' is the explicit no-assignment state; adding the first employee starts a normal list. */
    IF @CurrentEmployeeList=';'
    BEGIN
        UPDATE dbo.PIP_M_CheckListWOPM
        SET EmployeeList=@EmployeeID, UpdateUser=@UpdateUser, UpdateDate=GETDATE()
        WHERE IDTemplate=@IDTemplate;
    END
    ELSE IF @CurrentEmployeeList<>''
    BEGIN
        UPDATE dbo.PIP_M_CheckListWOPM
        SET EmployeeList=CASE
            WHEN (';' + @CurrentEmployeeList + ';' NOT LIKE '%;' + @EmployeeID + ';%')
                THEN @CurrentEmployeeList+';'+@EmployeeID
            ELSE @CurrentEmployeeList
        END
        WHERE IDTemplate=@IDTemplate;

        /* If every currently eligible employee is now explicitly assigned, normalize back to empty. */
        UPDATE T
        SET EmployeeList=''
        FROM dbo.PIP_M_CheckListWOPM T
        WHERE T.IDTemplate=@IDTemplate
          AND NOT EXISTS (
              SELECT 1
              FROM dbo.M_HRD_Employee E
              WHERE E.SectionID=T.SectionID
                AND ISNULL(E.TerminationDate,'')=''
                              AND (
               EXISTS (SELECT 1 FROM dbo.SysWebUserCompanyLocation CurrentPermission
                       WHERE CurrentPermission.AppID='INSPEC' AND CurrentPermission.UserID=(SELECT TOP 1 SU.UserID FROM dbo.SysWebUser SU WHERE SU.employeeid=E.EmployeeID)
                         AND CurrentPermission.CompanyID=@CurrentCompanyID
                         AND CurrentPermission.LocationID=@CurrentLocationID)
               OR EXISTS (SELECT 1 FROM dbo.F_SelectOneLogin('INSPEC', E.EmployeeID, '') LoginCompany
                          WHERE LoginCompany.CompanyID=@CurrentCompanyID
                            AND LoginCompany.LocationID=@CurrentLocationID)
           )
                AND (ISNULL(T.CompanyScope,'S')='A'
                     OR (';' + ISNULL(T.CompanyLocationList,'') + ';' LIKE '%;' + @CurrentCompanyID + @CurrentLocationID + ';%'))
                AND (';' + ISNULL(T.EmployeeList,'') + ';' NOT LIKE '%;' + E.EmployeeID + ';%')
          );
    END
END
COMMIT TRANSACTION;",
                    "@IDTemplate=" + id + GF.Str2 +
                    "@EmployeeID=" + employeeId + GF.Str2 +
                    "@Action=" + action + GF.Str2 +
                    "@UpdateUser=" + updateUser + GF.Str2 +
                    "@CurrentCompanyID=" + companyId + GF.Str2 +
                    "@CurrentLocationID=" + locationId);
                return new { success = true, message = "" };
            }
        }



        [WebMethod(EnableSession = true)]
        public static object GetGroupEquipment(string companyId, string locationId, string sectionId)
        {
            DataRow inspecUser = RequireMenuAccess(INSPEC_MENU_ID);
            // Group Equipment master is section-scoped. PIP_M_GroupEquipment
            // does not contain CompanyID / LocationID columns; authorization is
            // enforced against the caller's session and allowed SectionID.
            RequireAllowedSection(sectionId);
            using (var br = new WAL.BR.CF())
            {
                DataTable dt = br.EQuery(@"
SELECT GroupEquipment, Description
FROM dbo.PIP_M_GroupEquipment
WHERE SectionID=@SectionID",
"@SectionID=" + sectionId);
                var versionList = dt.AsEnumerable().Select(row => new
                {
                    GroupEquipment = row.Field<string>("GroupEquipment"),
                    Description = row["Description"] == DBNull.Value ? null : row.Field<string>("Description")
                }).ToList();

                JavaScriptSerializer serializer = new JavaScriptSerializer();
                return serializer.Serialize(versionList);
            }
        }
        [WebMethod(EnableSession = true)]
        public static object GetModelByGroupEquipment(string companyId, string locationId, string groupEqp, string sectionId)
        {
            DataRow inspecUser = RequireMenuAccess(INSPEC_MENU_ID);
            // Use the selected Template's SectionID explicitly; GroupEquipment
            // codes may be repeated in other Sections.
            RequireAllowedSection(sectionId);
            using (var br = new WAL.BR.CF())
            {
                DataTable dt = br.EQuery(@"
SELECT a.ModelCode, a.Remark
FROM dbo.PIP_M_GroupEquipment_Model a
INNER JOIN dbo.PIP_M_GroupEquipment B ON A.ID=B.ID
WHERE B.SectionID=@SectionID AND B.GroupEquipment=@GroupEquipment",
"@GroupEquipment=" + groupEqp + GF.Str2 +
"@SectionID=" + sectionId);
                var versionList = dt.AsEnumerable().Select(row => new
                {
                    ModelCode = row.Field<string>("ModelCode"),
                    Remark = row["Remark"] == DBNull.Value ? null : row.Field<string>("Remark")
                }).ToList();

                JavaScriptSerializer serializer = new JavaScriptSerializer();
                return serializer.Serialize(versionList);


            }

        }
    }
}
