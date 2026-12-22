using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;
using WAL;

namespace INSPEC.MasterPages
{
    public partial class Site1 : System.Web.UI.MasterPage
    {
        private string _legacyLoginBootstrapJson = String.Empty;

        protected void Page_Init(object sender, EventArgs e)
        {
            ucToolbar.ToolbarClick += UC_ToolbarClick;
            Page.PreRender += Site1_PreRender;

            // Scheduled Chief email links are signed bearer actions and intentionally
            // bypass normal INSPEC browser authentication.
            string chiefAction = (Request.QueryString["chiefAction"] ?? String.Empty).Trim().ToLowerInvariant();
            string chiefToken = (Request.QueryString["token"] ?? String.Empty).Trim();
            if ((chiefAction == "download" || chiefAction == "failure-download" || chiefAction == "approve") &&
                !String.IsNullOrWhiteSpace(chiefToken))
                return;

            EnsureAuthentication();
        }

        private void Site1_PreRender(object sender, EventArgs e)
        {
            hfLegacyLoginData.Value = _legacyLoginBootstrapJson ?? String.Empty;
        }

        private void EnsureAuthentication()
        {
            HttpContext context = HttpContext.Current;
            if (context == null)
                return;

            string legacyEmployeeID = String.Empty;
            string legacyPasswordHash = String.Empty;

            // Read the same legacy DataSet session used by Site_BS_5.Master.
            try
            {
                using (WAL.PB pb = new WAL.PB())
                {
                    System.Data.DataSet legacyData = pb.CacheLoggedOnUser;
                    if (legacyData != null &&
                        legacyData.Tables.Contains("User") &&
                        legacyData.Tables["User"].Rows.Count > 0)
                    {
                        legacyEmployeeID = Convert.ToString(pb.EmployeeID).Trim();
                        legacyPasswordHash = Convert.ToString(pb.pwd).Trim();

                        System.Data.DataTable userTable = legacyData.Tables["User"];
                        if (userTable.Columns.Contains("EmployeeID"))
                        {
                            string dataSetEmployeeID =
                                Convert.ToString(userTable.Rows[0]["EmployeeID"]).Trim();

                            if (!String.IsNullOrEmpty(dataSetEmployeeID) &&
                                !String.Equals(dataSetEmployeeID, legacyEmployeeID,
                                    StringComparison.OrdinalIgnoreCase))
                            {
                                legacyEmployeeID = String.Empty;
                                legacyPasswordHash = String.Empty;
                            }
                        }
                    }
                }
            }
            catch
            {
                legacyEmployeeID = String.Empty;
                legacyPasswordHash = String.Empty;
            }

            string authenticatedEmployeeID = GFC.TryCurrentEmployeeID();

            // A valid INSPEC_AUTH session always takes precedence over the legacy
            // WAL.PB cache. The legacy cache is only a one-time migration source;
            // it must never re-login the user and revoke a newer token.
            if (!String.IsNullOrEmpty(authenticatedEmployeeID))
            {
                string savedEmployeeID = Convert.ToString(
                    context.Session["INSPECFO_LEGACY_EMPLOYEEID"]).Trim();
                string savedLoginData = Convert.ToString(
                    context.Session["INSPECFO_LEGACY_LOGIN_DATA"]);
                HttpCookie authCookie = context.Request.Cookies[GFC.CookieName];
                string requestToken = authCookie == null
                    ? String.Empty : Convert.ToString(authCookie.Value).Trim();

                // Bootstrap the old client cache only when it still belongs to
                // the exact token that authenticated this request. Never replace
                // loginData from an older legacy session.
                if (!String.IsNullOrEmpty(savedLoginData) &&
                    String.Equals(savedEmployeeID, authenticatedEmployeeID,
                        StringComparison.OrdinalIgnoreCase) &&
                    !String.IsNullOrEmpty(requestToken))
                {
                    try
                    {
                        System.Web.Script.Serialization.JavaScriptSerializer serializer =
                            new System.Web.Script.Serialization.JavaScriptSerializer();
                        Dictionary<string, object> saved =
                            serializer.Deserialize<Dictionary<string, object>>(savedLoginData);
                        if (saved != null && saved.ContainsKey("token") &&
                            String.Equals(Convert.ToString(saved["token"]), requestToken,
                                StringComparison.Ordinal))
                        {
                            _legacyLoginBootstrapJson = savedLoginData;
                        }
                    }
                    catch
                    {
                        // A malformed legacy bootstrap must not affect authentication.
                    }
                }

                return;
            }

            // No valid INSPEC token exists. Allow the legacy cache to create a
            // token only once per ASP.NET browser session. If a migration was
            // already attempted, require an explicit login instead of issuing
            // duplicate tokens for the same legacy browser session.
            if (!String.IsNullOrEmpty(legacyEmployeeID))
            {
                string savedEmployeeID = Convert.ToString(
                    context.Session["INSPECFO_LEGACY_EMPLOYEEID"]).Trim();
                string savedLoginData = Convert.ToString(
                    context.Session["INSPECFO_LEGACY_LOGIN_DATA"]);

                if (!String.IsNullOrEmpty(savedEmployeeID) ||
                    !String.IsNullOrEmpty(savedLoginData))
                {
                    RedirectToInspecFOLogin(context);
                    return;
                }

                string browserGuid = Convert.ToString(
                    context.Session["INSPECFO_BROWSER_GUID"]).Trim();

                if (String.IsNullOrEmpty(browserGuid))
                {
                    browserGuid = Guid.NewGuid().ToString();
                    context.Session["INSPECFO_BROWSER_GUID"] = browserGuid;
                }

                object loginResult = INSPEC.Login.F_LoginFromLegacySession(
                    legacyEmployeeID,
                    legacyPasswordHash,
                    browserGuid,
                    context.Request.UserAgent ?? "Legacy INSPEC session");

                System.Web.Script.Serialization.JavaScriptSerializer resultSerializer =
                    new System.Web.Script.Serialization.JavaScriptSerializer();
                resultSerializer.MaxJsonLength = Int32.MaxValue;

                string resultJson = resultSerializer.Serialize(loginResult);
                Dictionary<string, object> result =
                    resultSerializer.Deserialize<Dictionary<string, object>>(resultJson);

                bool success = result != null &&
                    result.ContainsKey("success") &&
                    Convert.ToBoolean(result["success"]);

                if (!success)
                {
                    RedirectToInspecFOLogin(context);
                    return;
                }

                result["browserGuid"] = browserGuid;
                resultJson = resultSerializer.Serialize(result);

                context.Session["INSPECFO_LEGACY_EMPLOYEEID"] = legacyEmployeeID;
                context.Session["INSPECFO_LEGACY_LOGIN_DATA"] = resultJson;
                _legacyLoginBootstrapJson = resultJson;
                return;
            }

            // INSPECFO users without a legacy DataSet continue with their own token.
            RedirectToInspecFOLogin(context);
        }

        private void RedirectToInspecFOLogin(HttpContext context)
        {
            if (context == null || context.Response == null)
                return;

            // Do not clear the auth cookie from a redirect response.
            // A delayed response from an older request can arrive after a newer
            // login and otherwise erase the newly-issued browser session.
            // Preserve the originally requested page (including its query string)
            // so Login.aspx can return the user to that page after authentication.
            string returnUrl = String.Empty;
            try
            {
                string appRelativePath = context.Request.AppRelativeCurrentExecutionFilePath ?? String.Empty;
                if (!String.IsNullOrWhiteSpace(appRelativePath) &&
                    !String.Equals(appRelativePath, "~/Login.aspx", StringComparison.OrdinalIgnoreCase))
                {
                    returnUrl = appRelativePath +
                        (context.Request.Url == null ? String.Empty : context.Request.Url.Query);
                }
            }
            catch
            {
                returnUrl = String.Empty;
            }

            string loginUrl = VirtualPathUtility.ToAbsolute("~/Login.aspx") +
                "?session=expired";
            if (!String.IsNullOrWhiteSpace(returnUrl))
                loginUrl += "&ReturnUrl=" + HttpUtility.UrlEncode(returnUrl);

            context.Response.Redirect(loginUrl, true);
        }

        private void UC_ToolbarClick(object sender, ToolBarEventArgs_2 e)
        {
            I_ToolBar_2 page = Page as I_ToolBar_2;
            if (page != null)
            {
                page.Toolbar_Click(sender, e);
            }
        }

        public void TB_VisibleToolbar(bool value)
        {
            GF.ShowPanel(ref pnl_TB, value);
        }

        public void TB_IsConfirmMessage(ToolbarItem_2 item, bool value)
        {
            ucToolbar.IsConfirmMessage(item, value);
        }

        public void TB_SetConfirmMessage(ToolbarItem_2 item, string value)
        {
            ucToolbar.SetConfirmMessage(item, value);
        }

        public void TB_SetConfirmMessage(ToolbarItem_2 item, bool isConfirmMessage, string value)
        {
            ucToolbar.SetConfirmMessage(item, isConfirmMessage, value);
        }

        public void TB_SetIcon(ToolbarItem_2 item, string value)
        {
            ucToolbar.SetIcon(item, value);
        }

        public void TB_SetText(ToolbarItem_2 item, string value)
        {
            ucToolbar.SetText(item, value);
        }

        public void TB_SetWidth(ToolbarItem_2 item, string value)
        {
            ucToolbar.SetWidth(item, value);
        }

        public void TB_EnableButton(ToolbarItem_2 item, bool value)
        {
            ucToolbar.EnableButton(item, value);
        }

        public bool TB_EnableButton(ToolbarItem_2 item)
        {
            return ucToolbar.EnableButton(item);
        }

        public void TB_VisibleButton(ToolbarItem_2 item, bool value)
        {
            ucToolbar.VisibleButton(item, value);
        }

        public bool TB_VisibleButton(ToolbarItem_2 item)
        {
            return ucToolbar.VisibleButton(item);
        }

        public void TB_VisibleButton(ToolbarItem_2 item, bool value, string p_Text = "", string p_Icon = "", string p_Width = "")
        {
            ucToolbar.VisibleButton(item, value, p_Text, p_Icon, p_Width);
        }


        // BS5 Master compatibility properties.
        // Profile values are loaded once from the same PIP login function used by BS5.
        private System.Data.DataRow _legacyUserRow;

        private System.Data.DataRow LegacyUserRow
        {
            get
            {
                if (_legacyUserRow == null)
                {
                    string employeeID = GFC.CurrentEmployeeID();
                    if (!String.IsNullOrEmpty(employeeID))
                    {
                        using (var br = new WAL.BR.CF())
                        {
                            System.Data.DataTable dt = br.EQuery(
                                @"SELECT TOP 1
                                      A.EmployeeID, A.UserID, A.UserName, A.UserGroupID,
                                      A.IsAllowExportReport, A.CompanyID, A.CompanyName,
                                      A.BussinessID, A.LocationID, A.LocationName,
                                      A.HomeCurrencyID, A.HomeDecimal, A.ForeignCurrencyID,
                                      A.ForeignDecimal, A.BuildingType, A.CompanyID_Asli,
                                      A.LocationID_Asli, A.ParentEmployeeID, A.ParentePDR,
                                      A.ProfitCenterNo, A.ProfitCenterName, A.CCEmailPC,
                                      A.JobTitleID, A.JobTitleName, A.EmailAddress, A.CCEmail
                                  FROM dbo.F_SelectOneLogin('PIP', @EmployeeID, '') A",
                                "@EmployeeID=" + employeeID);
                            if (dt.Rows.Count > 0)
                                _legacyUserRow = dt.Rows[0];
                        }
                    }
                }
                return _legacyUserRow;
            }
        }

        private string LegacyValue(string column)
        {
            System.Data.DataRow row = LegacyUserRow;
            return row == null || row[column] == System.DBNull.Value
                ? String.Empty : Convert.ToString(row[column]).Trim();
        }

        private int LegacyIntValue(string column)
        {
            int value;
            return Int32.TryParse(LegacyValue(column), out value) ? value : 0;
        }

        private bool LegacyBoolValue(string column)
        {
            bool value;
            return Boolean.TryParse(LegacyValue(column), out value) && value;
        }

        public string Mn_hf_MP_Position
        {
            get { return Request.Form[hfMnMPPosition.UniqueID] ?? hfMnMPPosition.Value; }
            set { hfMnMPPosition.Value = value ?? String.Empty; }
        }
        public bool Mn_IsByPassLogonUser
        {
            get
            {
                string value = Request.Form[hfMnIsByPassLogonUser.UniqueID] ?? hfMnIsByPassLogonUser.Value;
                return String.Equals(value, "true", StringComparison.OrdinalIgnoreCase) || value == "1";
            }
            set { hfMnIsByPassLogonUser.Value = value ? "true" : "false"; }
        }
        public string Mn_lit_Title
        {
            get { return lit_Title.Text.Trim(); }
            set { lit_Title.Text = value ?? String.Empty; }
        }
        public string Mn_EmployeeID
        {
            get
            {
                string value = Request.Form[hfMnEmployeeID.UniqueID] ?? hfMnEmployeeID.Value;
                return String.IsNullOrWhiteSpace(value) ? GFC.CurrentEmployeeID() : value.Trim();
            }
        }
        public string Mn_UserID { get { return LegacyValue("UserID"); } }
        public string Mn_UserName { get { return LegacyValue("UserName"); } }
        public string Mn_UserGroupID { get { return LegacyValue("UserGroupID"); } }
        public string Mn_CompanyID
        {
            get { return Request.Form[hfMnCompanyID.UniqueID] ?? hfMnCompanyID.Value; }
            set { hfMnCompanyID.Value = value ?? String.Empty; }
        }
        public string Mn_CompanyName
        {
            get { return Request.Form[hfMnCompanyName.UniqueID] ?? hfMnCompanyName.Value; }
            set { hfMnCompanyName.Value = value ?? String.Empty; }
        }
        public string Mn_BussinessID { get { return LegacyValue("BussinessID"); } }
        public string Mn_LocationID
        {
            get { return Request.Form[hfMnLocationID.UniqueID] ?? hfMnLocationID.Value; }
            set { hfMnLocationID.Value = value ?? String.Empty; }
        }
        public string Mn_LocationName { get { return LegacyValue("LocationName"); } }
        public string Mn_HomeCurrencyID { get { return LegacyValue("HomeCurrencyID"); } }
        public string Mn_HomeDecimal { get { return LegacyValue("HomeDecimal"); } }
        public string Mn_ForeignCurrencyID { get { return LegacyValue("ForeignCurrencyID"); } }
        public string Mn_ForeignDecimal { get { return LegacyValue("ForeignDecimal"); } }
        public string Mn_BuildingType { get { return LegacyValue("BuildingType"); } }
        public string Mn_ActivePeriod { get; set; }
        public string Mn_CompanyID_Asli { get { return LegacyValue("CompanyID_Asli"); } }
        public string Mn_LocationID_Asli { get { return LegacyValue("LocationID_Asli"); } }
        public bool Mn_IsAllowExportReport { get { return LegacyBoolValue("IsAllowExportReport"); } }
        public string Mn_ParentEmployeeID { get { return LegacyValue("ParentEmployeeID"); } }
        public string Mn_ParentePDR { get { return LegacyValue("ParentePDR"); } }
        public string Mn_ProfitCenterNo { get { return LegacyValue("ProfitCenterNo"); } }
        public string Mn_ProfitCenterName { get { return LegacyValue("ProfitCenterName"); } }
        public int Mn_CCEmailPC { get { return LegacyIntValue("CCEmailPC"); } }
        public string Mn_JobTitleID { get { return LegacyValue("JobTitleID"); } }
        public string Mn_JobTitleName { get { return LegacyValue("JobTitleName"); } }
        public string Mn_EmailAddress { get { return LegacyValue("EmailAddress"); } }
        public int Mn_CCEmail { get { return LegacyIntValue("CCEmail"); } }

        protected void Page_Load(object sender, EventArgs e)
        {

        }
    }
}