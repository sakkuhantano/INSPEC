using System;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Collections.Generic;
using System.Web;
using System.Web.UI.WebControls;
using WAL;

namespace INSPEC.Secure
{
    public partial class M_InspectionSectionSchedule : WAL.PB, WAL.I_ToolBar_2
    {
        private const string _MenuID = "10018";

        protected void Page_Load(object sender, EventArgs e)
        {
            if (!IsPostBack)
            {
                if (base.AllowRead(_MenuID) == 2) throw new Exception(WAL.GF.MSG_ACCESS_DENIED);
                DataTable menus = ((DataSet)Session[GF.Key_CacheLoggedOnUser]).Tables["UserGroupMenu"];
                string caption = menus.AsEnumerable().Where(a => a["MenuID"].Equals(_MenuID))
                    .Select(a => a["Description"]).FirstOrDefault().ToString();
                Master.Mn_lit_Title = WAL.PB.AppID + " -> " + (caption ?? "Inspection Section Schedule");
                InitToolbar();
                prepareScreen();
            }
        }

        public void Toolbar_Click(object sender, ToolBarEventArgs_2 e)
        {
            switch (e.ToolbarItem)
            {
                case ToolbarItem_2.New:
                    prepareScreen();
                    break;
                case ToolbarItem_2.Save:
                    save();
                    break;
                case ToolbarItem_2.Delete:
                    txtConfirmAction.Text = "";
                    GF.ConfirmMsg_2(Page, txtConfirmAction.ClientID,
                        "Remove the active custom section schedules for this template version?", "2");
                    break;
            }
        }

        private void InitToolbar()
        {
            Master.TB_VisibleToolbar(true);
            Master.TB_VisibleButton(ToolbarItem_2.New, true);
            Master.TB_VisibleButton(ToolbarItem_2.Save, true);
            Master.TB_VisibleButton(ToolbarItem_2.Delete, false);
            Master.TB_VisibleButton(ToolbarItem_2.Previous, false);
            Master.TB_VisibleButton(ToolbarItem_2.Next, false);
            Master.TB_IsConfirmMessage(ToolbarItem_2.Delete, false);
        }

        protected void lbtn_PreRender(object sender, EventArgs e) { GF.AddAttdisabled_2(sender); }

        private void prepareScreen()
        {
            lblCompany.Text = HttpUtility.HtmlEncode(Master.Mn_CompanyID);
            lblLocation.Text = HttpUtility.HtmlEncode(Master.Mn_LocationID);
            txtEffectiveFrom.Text = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            BindTemplates();
            bindSections();
            Master.TB_VisibleButton(ToolbarItem_2.Delete, false);
        }

        private void BindTemplates()
        {
            using (var br = new WAL.BR.CF())
            {
                bool isSA = String.Equals(Master.Mn_UserID, "sa", StringComparison.OrdinalIgnoreCase);
                DataTable dt = br.EQueryP(@"
SELECT T.IDTemplate,T.TemplateNo,T.TemplateName
FROM dbo.PIP_M_CheckListWOPM T JOIN PIP_M_Section sec ON sec.SectionID=T.SectionID
WHERE T.IsActive=1 AND ISNULL(T.TemplateType,'W')='I'
  AND (ISNULL(T.CompanyScope,'S')='A'
       OR (';' + ISNULL(T.CompanyLocationList,'') + ';' LIKE '%;' + @CompanyID + @LocationID + ';%'))
  AND (@IsSA=1 OR ISNULL(sec.ProfitCenterNo,'')=@ProfitCenterNo)
  AND EXISTS (SELECT 1 FROM dbo.PIP_M_CheckListWOPM_Version V
              WHERE V.IDTemplate=T.IDTemplate AND V.Status='Active')
ORDER BY T.TemplateNo,T.TemplateName",
                    new SqlParameter[] {
                        new SqlParameter("@CompanyID", Master.Mn_CompanyID),
                        new SqlParameter("@LocationID", Master.Mn_LocationID),
                        new SqlParameter("@IsSA", isSA ? 1 : 0),
                        new SqlParameter("@ProfitCenterNo", Master.Mn_ProfitCenterNo)
                    });
                ddlTemplate.Items.Clear();
                ddlTemplate.Items.Add(new ListItem("-- Select Inspection Template --", ""));
                foreach (DataRow row in dt.Rows)
                    ddlTemplate.Items.Add(new ListItem(
                        Convert.ToString(row["TemplateNo"]) + " - " + Convert.ToString(row["TemplateName"]),
                        Convert.ToString(row["IDTemplate"])));
            }
            BindVersions();
        }

        protected void ddlTemplate_SelectedIndexChanged(object sender, EventArgs e)
        {
            BindVersions();
            open();
        }

        protected void ddlVersion_SelectedIndexChanged(object sender, EventArgs e) { open(); }

        private void BindVersions()
        {
            ddlVersion.Items.Clear();
            ddlVersion.Items.Add(new ListItem("-- Select Published Version --", ""));
            int templateId;
            if (!Int32.TryParse(ddlTemplate.SelectedValue, out templateId) || templateId <= 0) return;
            using (var br = new WAL.BR.CF())
            {
                DataTable dt = br.EQueryP(@"
SELECT V.IDVersion,V.Version,V.Status
FROM dbo.PIP_M_CheckListWOPM_Version V
JOIN dbo.PIP_M_CheckListWOPM T ON T.IDTemplate=V.IDTemplate JOIN PIP_M_Section sec on sec.sectionid=t.sectionid
WHERE V.IDTemplate=@IDTemplate AND V.Status IN ('Active','Archieved')
  AND (ISNULL(T.CompanyScope,'S')='A'
       OR (';' + ISNULL(T.CompanyLocationList,'') + ';' LIKE '%;' + @CompanyID + @LocationID + ';%'))
  AND (@IsSA=1 OR ISNULL(sec.ProfitCenterNo,'')=@ProfitCenterNo)
ORDER BY CASE WHEN V.Status='Active' THEN 0 ELSE 1 END, V.Version DESC",
                    new SqlParameter[] {
                        new SqlParameter("@IDTemplate", templateId),
                        new SqlParameter("@CompanyID", Master.Mn_CompanyID),
                        new SqlParameter("@LocationID", Master.Mn_LocationID),
                        new SqlParameter("@IsSA", String.Equals(Master.Mn_UserID, "sa", StringComparison.OrdinalIgnoreCase) ? 1 : 0),
                        new SqlParameter("@ProfitCenterNo", Master.Mn_ProfitCenterNo)
                    });
                foreach (DataRow row in dt.Rows)
                    ddlVersion.Items.Add(new ListItem(
                        "v" + Convert.ToString(row["Version"]) + " (" + Convert.ToString(row["Status"]) + ")",
                        Convert.ToString(row["IDVersion"])));
            }
        }

        // Same page lifecycle as the other INSPEC master pages: select, open, refresh.
        private void open()
        {
            bindSections();
            Master.TB_VisibleButton(ToolbarItem_2.Delete, ddlTemplate.SelectedValue != "" && ddlVersion.SelectedValue != "");
        }

        private DataView searchList(string keyword)
        {
            using (var br = new WAL.BR.CF())
            {
                bool isSA = String.Equals(Master.Mn_UserID, "sa", StringComparison.OrdinalIgnoreCase);
                DataTable dt = br.EQueryP(@"
SELECT TOP 50 T.IDTemplate,T.TemplateNo,T.TemplateName
FROM dbo.PIP_M_CheckListWOPM T join pip_m_section sec on sec.sectionid=t.sectionid
WHERE T.IsActive=1 AND ISNULL(T.TemplateType,'W')='I'
  AND (T.TemplateNo LIKE '%' + @Keyword + '%' OR T.TemplateName LIKE '%' + @Keyword + '%')
  AND (ISNULL(T.CompanyScope,'S')='A'
       OR (';' + ISNULL(T.CompanyLocationList,'') + ';' LIKE '%;' + @CompanyID + @LocationID + ';%'))
  AND (@IsSA=1 OR ISNULL(sec.ProfitCenterNo,'')=@ProfitCenterNo)
ORDER BY T.TemplateNo",
                    new SqlParameter[] {
                        new SqlParameter("@Keyword", (keyword ?? "").Trim()),
                        new SqlParameter("@CompanyID", Master.Mn_CompanyID),
                        new SqlParameter("@LocationID", Master.Mn_LocationID),
                        new SqlParameter("@IsSA", isSA ? 1 : 0),
                        new SqlParameter("@ProfitCenterNo", Master.Mn_ProfitCenterNo)
                    });
                return dt.DefaultView;
            }
        }

        private void bindSections()
        {
            int templateId, versionId;
            if (!Int32.TryParse(ddlTemplate.SelectedValue, out templateId) ||
                !Int32.TryParse(ddlVersion.SelectedValue, out versionId))
            {
                rptSections.DataSource = null;
                rptSections.DataBind();
                lblNoSections.Visible = true;
                lblSectionCount.Text = "0 section";
                return;
            }

            using (var br = new WAL.BR.CF())
            {
                DataTable dt = br.EQueryP(@"
SELECT S.IDSection,S.SectionName,
       STUFF((SELECT '; ' + I2.ItemLabel
              FROM dbo.PIP_M_CheckListWOPM_Item I2
              WHERE I2.IDSection=S.IDSection
              ORDER BY I2.DisplayOrder,I2.IDItem
              FOR XML PATH(''),TYPE).value('.','varchar(max)'),1,2,'') AS ItemSummary,
       ISNULL((SELECT TOP 1 X.ScheduleTimes
               FROM dbo.PIP_M_InspectionSectionSchedule X
               WHERE X.CompanyID=@CompanyID AND X.LocationID=@LocationID
                 AND X.IDTemplate=@IDTemplate AND X.IDVersion=@IDVersion
                 AND X.IDSection=S.IDSection AND X.IsActive=1
                 AND X.EffectiveTo IS NULL
               ORDER BY X.EffectiveFrom DESC,X.InspectionSectionScheduleID DESC),'') AS ScheduleTimes
FROM dbo.PIP_M_CheckListWOPM_Section S
JOIN dbo.PIP_M_CheckListWOPM_Version V ON V.IDVersion=S.IDVersion
JOIN dbo.PIP_M_CheckListWOPM T ON T.IDTemplate=V.IDTemplate join pip_m_section sec on sec.sectionid=t.sectionid
WHERE V.IDTemplate=@IDTemplate AND V.IDVersion=@IDVersion
  AND (ISNULL(T.CompanyScope,'S')='A'
       OR (';' + ISNULL(T.CompanyLocationList,'') + ';' LIKE '%;' + @CompanyID + @LocationID + ';%'))
  AND (@IsSA=1 OR ISNULL(sec.ProfitCenterNo,'')=@ProfitCenterNo)
  AND EXISTS (SELECT 1 FROM dbo.PIP_M_CheckListWOPM_Item I WHERE I.IDSection=S.IDSection)
ORDER BY S.DisplayOrder,S.IDSection",
                    new SqlParameter[] {
                        new SqlParameter("@CompanyID", Master.Mn_CompanyID),
                        new SqlParameter("@LocationID", Master.Mn_LocationID),
                        new SqlParameter("@IsSA", String.Equals(Master.Mn_UserID, "sa", StringComparison.OrdinalIgnoreCase) ? 1 : 0),
                        new SqlParameter("@ProfitCenterNo", Master.Mn_ProfitCenterNo),
                        new SqlParameter("@IDTemplate", templateId),
                        new SqlParameter("@IDVersion", versionId)
                    });
                dt.Columns.Add("IsScheduled", typeof(bool));
                foreach (DataRow row in dt.Rows)
                    row["IsScheduled"] = !String.IsNullOrWhiteSpace(Convert.ToString(row["ScheduleTimes"]));
                rptSections.DataSource = dt;
                rptSections.DataBind();
                lblSectionCount.Text = dt.Rows.Count.ToString(CultureInfo.InvariantCulture) +
                    (dt.Rows.Count == 1 ? " section" : " sections");
                lblNoSections.Visible = dt.Rows.Count == 0;
            }
        }

        private bool save()
        {
            int templateId, versionId;
            DateTime effectiveFrom;
            if (!Int32.TryParse(ddlTemplate.SelectedValue, out templateId) ||
                !Int32.TryParse(ddlVersion.SelectedValue, out versionId))
            {
                GF.MsgBox(this, "Pilih Inspection Template dan Published Version.", "BS-5.3.0");
                return false;
            }
            if (!DateTime.TryParseExact(txtEffectiveFrom.Text, "yyyy-MM-dd",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out effectiveFrom))
            {
                GF.MsgBox(this, "Effective From tidak valid.", "BS-5.3.0");
                return false;
            }

            var selected = new List<Tuple<int, string>>();
            foreach (RepeaterItem item in rptSections.Items)
            {
                var check = item.FindControl("chkEnabled") as CheckBox;
                var idField = item.FindControl("hidIDSection") as HiddenField;
                var timeField = item.FindControl("hidScheduleTimes") as HiddenField;
                if (check == null || idField == null || timeField == null) continue;
                int sectionId;
                if (!Int32.TryParse(idField.Value, out sectionId)) continue;
                string[] times = (timeField.Value ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(x => x.Trim()).Distinct().OrderBy(x => x).ToArray();
                if (check.Checked)
                {
                    if (times.Length == 0 || times.Any(x => !System.Text.RegularExpressions.Regex.IsMatch(x, @"^([01]\d|2[0-3]):[0-5]\d$")))
                    {
                        GF.MsgBox(this, "Setiap section yang dicentang harus memiliki minimal satu Schedule Time dengan format HH:mm.", "BS-5.3.0");
                        return false;
                    }
                    selected.Add(Tuple.Create(sectionId, String.Join(";", times)));
                }
            }

            // Dropdown values are client-controlled; repeat the access check before saving.
            using (var br = new WAL.BR.CF())
            {
                DataTable access = br.EQueryP(@"
SELECT TOP 1 T.IDTemplate
FROM dbo.PIP_M_CheckListWOPM T join pip_m_section sec on sec.sectionid=t.sectionid
JOIN dbo.PIP_M_CheckListWOPM_Version V ON V.IDTemplate=T.IDTemplate AND V.IDVersion=@IDVersion
WHERE T.IDTemplate=@IDTemplate 
  AND T.IsActive=1 AND ISNULL(T.TemplateType,'W')='I'
  AND V.Status IN ('Active','Archieved')
  AND (ISNULL(T.CompanyScope,'S')='A'
       OR (';' + ISNULL(T.CompanyLocationList,'') + ';' LIKE '%;' + @CompanyID + @LocationID + ';%'))
  AND (@IsSA=1 OR ISNULL(sec.ProfitCenterNo,'')=@ProfitCenterNo)",
                    new SqlParameter[] {
                        new SqlParameter("@IDTemplate", templateId),
                        new SqlParameter("@IDVersion", versionId),
                        new SqlParameter("@CompanyID", Master.Mn_CompanyID),
                        new SqlParameter("@LocationID", Master.Mn_LocationID),
                        new SqlParameter("@IsSA", String.Equals(Master.Mn_UserID, "sa", StringComparison.OrdinalIgnoreCase) ? 1 : 0),
                        new SqlParameter("@ProfitCenterNo", Master.Mn_ProfitCenterNo)
                    });
                if (access.Rows.Count == 0)
                {
                    GF.MsgBox(this, "Template tidak tersedia untuk Company / Profit Center user ini.", "BS-5.3.0");
                    return false;
                }
            }

            string versionLabel = ddlVersion.SelectedItem.Text.Split(' ')[0].Replace("v", "");
            var parameters = new List<SqlParameter> {
                new SqlParameter("@CompanyID", Master.Mn_CompanyID),
                new SqlParameter("@LocationID", Master.Mn_LocationID),
                new SqlParameter("@IDTemplate", templateId),
                new SqlParameter("@IDVersion", versionId),
                new SqlParameter("@TemplateVersion", versionLabel),
                new SqlParameter("@EffectiveFrom", effectiveFrom.Date),
                new SqlParameter("@UpdateUser", Master.Mn_EmployeeID)
            };
            string sql = @"
SET XACT_ABORT ON;
BEGIN TRANSACTION;
DECLARE @InspectionSectionScheduleID BIGINT;
IF EXISTS
(
    SELECT 1 FROM dbo.PIP_M_InspectionSectionSchedule WITH (UPDLOCK,HOLDLOCK)
    WHERE CompanyID=@CompanyID AND LocationID=@LocationID
      AND IDTemplate=@IDTemplate AND IDVersion=@IDVersion
      AND IsActive=1 AND EffectiveFrom>=@EffectiveFrom
)
BEGIN
    ROLLBACK TRANSACTION;
    RAISERROR('Effective From harus lebih besar dari tanggal mulai konfigurasi aktif sebelumnya.',16,1);
    RETURN;
END;
UPDATE dbo.PIP_M_InspectionSectionSchedule
SET EffectiveTo=DATEADD(DAY,-1,@EffectiveFrom),IsActive=0,
    UpdateUser=@UpdateUser,UpdateDate=GETDATE()
WHERE CompanyID=@CompanyID AND LocationID=@LocationID
  AND IDTemplate=@IDTemplate AND IDVersion=@IDVersion
  AND IsActive=1 AND EffectiveTo IS NULL;
";
            for (int i = 0; i < selected.Count; i++)
            {
                sql += @"
SELECT @InspectionSectionScheduleID=ISNULL(MAX(InspectionSectionScheduleID),0)+1
FROM dbo.PIP_M_InspectionSectionSchedule WITH (UPDLOCK,HOLDLOCK);
INSERT dbo.PIP_M_InspectionSectionSchedule
(InspectionSectionScheduleID,CompanyID,LocationID,IDTemplate,IDVersion,TemplateVersion,IDSection,ScheduleTimes,
 EffectiveFrom,EffectiveTo,IsActive,EntryUser,EntryDate)
VALUES
(@InspectionSectionScheduleID,@CompanyID,@LocationID,@IDTemplate,@IDVersion,@TemplateVersion,@Section" + i + @",@Times" + i + @",
 @EffectiveFrom,NULL,1,@UpdateUser,GETDATE());";
                parameters.Add(new SqlParameter("@Section" + i, selected[i].Item1));
                parameters.Add(new SqlParameter("@Times" + i, selected[i].Item2));
            }
            sql += " COMMIT TRANSACTION;";
            using (var br = new WAL.BR.CF()) br.EQueryP(sql, parameters.ToArray());
            GF.MsgBox(this, "Inspection Section Schedule berhasil disimpan.", "BS-5.3.0");
            open();
            return true;
        }

        private bool delete()
        {
            int templateId, versionId;
            if (!Int32.TryParse(ddlTemplate.SelectedValue, out templateId) ||
                !Int32.TryParse(ddlVersion.SelectedValue, out versionId)) return false;
            using (var br = new WAL.BR.CF())
            {
                DataTable access = br.EQueryP(@"
SELECT TOP 1 T.IDTemplate
FROM dbo.PIP_M_CheckListWOPM T join pip_m_section sec on sec.sectionid=t.sectionid
JOIN dbo.PIP_M_CheckListWOPM_Version V ON V.IDTemplate=T.IDTemplate AND V.IDVersion=@IDVersion
WHERE T.IDTemplate=@IDTemplate 
  AND (ISNULL(T.CompanyScope,'S')='A'
       OR (';' + ISNULL(T.CompanyLocationList,'') + ';' LIKE '%;' + @CompanyID + @LocationID + ';%'))
  AND (@IsSA=1 OR ISNULL(sec.ProfitCenterNo,'')=@ProfitCenterNo)",
                    new SqlParameter[] {
                        new SqlParameter("@IDTemplate", templateId),
                        new SqlParameter("@IDVersion", versionId),
                        new SqlParameter("@CompanyID", Master.Mn_CompanyID),
                        new SqlParameter("@LocationID", Master.Mn_LocationID),
                        new SqlParameter("@IsSA", String.Equals(Master.Mn_UserID, "sa", StringComparison.OrdinalIgnoreCase) ? 1 : 0),
                        new SqlParameter("@ProfitCenterNo", Master.Mn_ProfitCenterNo)
                    });
                if (access.Rows.Count == 0)
                    throw new HttpException(403, "Template is outside the current user's Company / Profit Center access.");

                br.EQueryP(@"
UPDATE dbo.PIP_M_InspectionSectionSchedule
SET EffectiveTo=CASE WHEN EffectiveFrom<CONVERT(DATETIME,CONVERT(VARCHAR(10),GETDATE(),120),120)
                     THEN DATEADD(DAY,-1,CONVERT(DATETIME,CONVERT(VARCHAR(10),GETDATE(),120),120))
                     ELSE EffectiveFrom END,
    IsActive=0,UpdateUser=@UserID,UpdateDate=GETDATE()
WHERE CompanyID=@CompanyID AND LocationID=@LocationID
  AND IDTemplate=@IDTemplate AND IDVersion=@IDVersion AND IsActive=1 AND EffectiveTo IS NULL",
                    new SqlParameter[] {
                        new SqlParameter("@UserID", Master.Mn_EmployeeID),
                        new SqlParameter("@CompanyID", Master.Mn_CompanyID),
                        new SqlParameter("@LocationID", Master.Mn_LocationID),
                        new SqlParameter("@IDTemplate", templateId),
                        new SqlParameter("@IDVersion", versionId)
                    });
            }
            bindSections();
            Master.TB_VisibleButton(ToolbarItem_2.Delete, false);
            return true;
        }

        protected void TextBox_TextChanged(object sender, EventArgs e)
        {
            if (GF.SplitStr(txtConfirmAction.Text)[0] == "2")
                delete();
        }
    }
}