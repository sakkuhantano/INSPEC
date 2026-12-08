using OfficeOpenXml;
using OfficeOpenXml.Style;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Xml;
using System.Web;
using System.Web.UI;
using System.Web.UI.HtmlControls;
using System.Web.UI.WebControls;
using WAL;

namespace INSPEC.Secure
{
    public partial class T_DailyLogEmployee : WAL.PB, WAL.I_ToolBar_2
    {
        private const string _MenuID = "11011";
        private bool waitingForBrowserContext;
        private bool initialContextPost;
        private string selectedCompanyId = "", selectedLocationId = "";
        private string contextStage = "initial";
        private string contextMessage = "Menyiapkan Company dan Location aktif...";
        private readonly string contextResponseId = Guid.NewGuid().ToString("N");

        // Explicit bootstrap fields are selection hints, never authorization.
        private bool TryReadBrowserContext()
        {
            string masterCompany = (Master.Mn_CompanyID ?? "").Trim();
            string masterLocation = (Master.Mn_LocationID ?? "").Trim();
            string postedCompany = (Request.Form["laDailyLogCompany"] ?? "").Trim();
            string postedLocation = (Request.Form["laDailyLogLocation"] ?? "").Trim();
            if (initialContextPost)
            {
                if ((masterCompany.Length > 0 && postedCompany.Length > 0 && !String.Equals(masterCompany, postedCompany, StringComparison.Ordinal)) ||
                    (masterLocation.Length > 0 && postedLocation.Length > 0 && !String.Equals(masterLocation, postedLocation, StringComparison.Ordinal)))
                {
                    contextStage = "conflict";
                    contextMessage = "Pilihan organisasi MasterPage dan Daily Log berbeda. Silakan klik Coba lagi.";
                    return false;
                }
                // Both explicit fields come from the same browser selection.
                if (postedCompany.Length > 0 && postedLocation.Length > 0)
                {
                    selectedCompanyId = postedCompany;
                    selectedLocationId = postedLocation;
                }
                else
                {
                    selectedCompanyId = masterCompany;
                    selectedLocationId = masterLocation;
                }
            }
            else
            {
                // Normal actions must still use current MasterPage selection.
                selectedCompanyId = masterCompany;
                selectedLocationId = masterLocation;
            }
            if (selectedCompanyId.Length == 0 || selectedLocationId.Length == 0)
            {
                contextStage = "missing";
                contextMessage = "Server belum menerima pasangan Company/Location lengkap. Master: " +
                    (masterCompany.Length > 0 ? "Company ada" : "Company kosong") + ", " +
                    (masterLocation.Length > 0 ? "Location ada" : "Location kosong") + ". Daily Log: " +
                    (postedCompany.Length > 0 ? "Company ada" : "Company kosong") + ", " +
                    (postedLocation.Length > 0 ? "Location ada" : "Location kosong") + ". Klik Coba lagi.";
                return false;
            }
            if (selectedCompanyId.Length > 10 || selectedLocationId.Length > 3)
            {
                contextStage = "invalid";
                contextMessage = "Panjang Company atau Location tidak valid. Silakan hubungi administrator.";
                return false;
            }
            contextStage = "received";
            return true;
        }

        // New controls are in the same ContentPlaceHolder naming container.
        // No generated designer fields are required by this code-behind.
        private T ContextControl<T>(string id) where T : Control
        {
            T control = ddlSectionID.NamingContainer.FindControl(id) as T;
            if (control == null) throw new InvalidOperationException("Kontrol inisialisasi Daily Log belum tersedia: " + id);
            return control;
        }

        // This event never writes data. The authorized context is built in OnInit.
        protected void btnInitializeDailyLogContext_Click(object sender, EventArgs e) { }

        protected void Page_Load(object sender, EventArgs e)
        {
            // Validasi izin menu juga pada postback (baseline OrgAccess).
            if (base.AllowRead(_MenuID) == 2)
                throw new Exception(WAL.GF.MSG_ACCESS_DENIED);

            if (!IsPostBack)
            {
                using (WAL.BR.SysWebMenu sw = new WAL.BR.SysWebMenu())
                {
                    sw.AppID = PB.AppID;
                    sw.MenuID = _MenuID;
                    if (sw.SelectOneByMenuID().Rows.Count > 0)
                    {
                        Master.Mn_lit_Title = WAL.PB.AppID + " -> " + sw.Description;
                    }
                }
            }

            LinkButton bootstrap = ContextControl<LinkButton>("btnInitializeDailyLogContext");
            ScriptManager manager = ScriptManager.GetCurrent(Page);
            manager.RegisterAsyncPostBackControl(bootstrap);
            // Explicitly refresh the conditional panel for its initialization event.
            if (initialContextPost && manager.IsInAsyncPostBack)
                upLogAktivitas.Update();
            bootstrap.Attributes["data-la-target"] = bootstrap.UniqueID;
            SetOrganizationControls(OrganizationReady);
            if (!OrganizationReady) return;

            // Lists are built from current server authorization, not ViewState.
            // Synchronize after LoadPostData and before any control event runs.
            SynchronizeSectionDropdown();
            SynchronizeLogTypeDropdown();

            // Scope is rebuilt every request. Ignore events from a prior organization or empty view.
            string[] previousScope = ViewState["LoginScope"] as string[];
            organizationChanged = initialContextPost || (IsPostBack && (previousScope == null || previousScope.Length < 5 ||
                !previousScope.Take(5).SequenceEqual(loginScope.Take(5))));
            if (organizationChanged)
            {
                ResetDetail();
                SummaryOpen = false;
                SummaryPage = 1;
                SummarySearch = "";
                CurrentPage = 1;
                txtSearch.Text = "";
                ddlStatus.SelectedValue = "all";
                ddlPageSize.SelectedValue = "10";
                SelectedIso = TodayIso;
                ddlSectionID.SelectedValue = policySection;
                ddlLogType.SelectedValue = GetDailyLogPolicy().DefaultLogType;
                ViewState.Remove("DashboardContext");
                SafeBind();
            }

            // With ViewState disabled, OnInit restores the valid posted LogType.
            // Compare with the last rendered dashboard explicitly: SelectedIndexChanged
            // is not a reliable change detector for lists rebuilt in OnInit.
            string[] previousDashboard = ViewState["DashboardContext"] as string[];
            if (!organizationChanged && IsPostBack && previousDashboard != null &&
                previousDashboard.Length >= 3 &&
                (!String.Equals(previousDashboard[1], SelectedLogType, StringComparison.Ordinal) ||
                 !String.Equals(previousDashboard[2], policySection, StringComparison.Ordinal)))
            {
                CurrentPage = 1;
                SummaryPage = 1;
                SummarySearch = "";
                SummaryOpen = false;
                ResetDetail();
                SafeBind();
            }
            if (filterAdjusted)
            {
                ResetDetail(); SummaryOpen = false; SafeBind();
                ShowNotice("Filter disesuaikan", "Jenis log mengikuti konfigurasi Section yang dipilih. Jika ALL tidak memiliki konfigurasi atau jenis log bersama, gunakan Section yang tersedia.", false);
            }
            if (!IsPostBack)
            {
                SelectedIso = TodayIso;
                CurrentPage = 1;
                ddlStatus.SelectedValue = "all";
                ddlPageSize.SelectedValue = "10";
                // Dropdown sudah dibentuk di OnInit. ALL hanya ada untuk supervisor multi-section.
                ddlSectionID.SelectedValue = policySection;
                ViewState["LastSectionID"] = SelectedSectionCode;
                if (ddlLogType.Items.Count == 0)
                    throw new InvalidOperationException("Master Jenis Log aktif belum tersedia.");
                ddlLogType.SelectedValue = GetDailyLogPolicy().DefaultLogType;
                SafeBind();
            }
        }

        public void Toolbar_Click(object sender, ToolBarEventArgs_2 e)
        {
            switch (e.ToolbarItem)
            {
                case ToolbarItem_2.Refresh:
                    break;
            }
        }
        private void InitToolbar()
        {
            Master.TB_VisibleToolbar(true);
            Master.TB_VisibleButton(WAL.ToolbarItem_2.Refresh, true);
        }

        private const string IsoFormat = "yyyy-MM-dd";
        private sealed class DailyLogPolicy
        {
            public int ConfigID;
            public string CompanyID, LocationID, ProfitCenterNo, DefaultLogType, PolicyStamp, SectionID;
            public bool AllowWeekendBackfill, AllowHolidayBackfill, AllowMassLeaveBackfill;
            public bool AllowNightShift, IsStatusRequired, AllowOverlap, AllowAllActiveLogTypes;
            public TimeSpan NightShiftCutoff;
            public int MaxDurationHours;
            public DataTable LogTypes;
        }

        // Instance field: one snapshot per HTTP request, never Session/static.
        private DailyLogPolicy requestPolicy, writePolicy;
        private string policySection;
        private bool filterAdjusted;
        private bool organizationChanged;
        private bool configurationUnavailable;
        private bool OrganizationReady { get { return !configurationUnavailable && requestPolicy != null && loginScope != null; } }
        private readonly Dictionary<string, DailyLogPolicy> sectionPolicies = new Dictionary<string, DailyLogPolicy>(StringComparer.Ordinal);
        private DailyLogPolicy GetDailyLogPolicy()
        {
            if (writePolicy != null) return writePolicy;
            if (requestPolicy == null) throw new InvalidOperationException("Konfigurasi belum tersedia.");
            return requestPolicy;
        }
        private DailyLogPolicy LoadSectionPolicy(string section)
        {
            DailyLogPolicy cached;
            if (sectionPolicies.TryGetValue(section, out cached)) return cached;
            if (section == "ALL" || !allowedSectionCodes.Contains(section)) throw new InvalidOperationException("Section tidak diizinkan.");
            DailyLogPolicy p = ReadDailyLogSectionPolicy(loginScope, section);
            if (p == null)
            {
                configurationUnavailable = true;
                return null;
            }
            sectionPolicies.Add(section, p);
            return p;
        }

        private static DailyLogPolicy ReadDailyLogSectionPolicy(string[] scope, string section)
        {
            DataTable rows;
            using (BRC.T_DailyLogEmployee br = new BRC.T_DailyLogEmployee())
            {
                rows = br.ResolveConfig(scope[0], scope[1].Trim(),
                    scope[2].Trim(), scope[3].Trim(), section, true, true);
            }
            if (rows == null)
                throw new InvalidOperationException("Hasil konfigurasi tidak dapat dimuat.");
            if (rows.Rows.Count == 0)
                return null;
            DataRow r = rows.Rows[0];
            DailyLogPolicy p = new DailyLogPolicy();
            p.ConfigID = (int)r["ConfigID"];
            p.SectionID = (string)r["PolicySectionID"];
            if (!String.Equals(p.SectionID, section, StringComparison.Ordinal) || !String.Equals((string)r["LoginSectionID"], scope[4], StringComparison.Ordinal))
                throw new InvalidOperationException("Section login berubah. Muat ulang halaman.");
            p.CompanyID = (string)r["LoginCompanyID"];
            p.LocationID = (string)r["LoginLocationID"];
            p.ProfitCenterNo = (string)r["LoginProfitCenterNo"];
            p.DefaultLogType = (string)r["DefaultLogType"];
            p.PolicyStamp = (string)r["PolicyStamp"];
            p.AllowWeekendBackfill = (bool)r["AllowWeekendBackfill"];
            p.AllowHolidayBackfill = (bool)r["AllowHolidayBackfill"];
            p.AllowMassLeaveBackfill = (bool)r["AllowMassLeaveBackfill"];
            p.AllowNightShift = (bool)r["AllowNightShift"];
            p.IsStatusRequired = (bool)r["IsStatusRequired"];
            p.AllowOverlap = (bool)r["AllowOverlap"];
            p.AllowAllActiveLogTypes = (bool)r["AllowAllActiveLogTypes"];
            p.NightShiftCutoff = (TimeSpan)r["NightShiftCutoff"];
            p.MaxDurationHours = (int)r["MaxDurationHours"];
            p.LogTypes = new DataTable("AllowedLogTypes");
            p.LogTypes.Columns.Add("Code", typeof(string));
            p.LogTypes.Columns.Add("Name", typeof(string));
            HashSet<string> codes = new HashSet<string>(StringComparer.Ordinal);
            int defaults = 0;
            foreach (DataRow row in rows.Rows)
            {
                string code = (string)row["Code"];
                if ((int)row["ConfigID"] != p.ConfigID ||
                    !String.Equals((string)row["PolicyStamp"], p.PolicyStamp, StringComparison.Ordinal) ||
                    !codes.Add(code))
                    throw new InvalidOperationException("Hasil konfigurasi tidak konsisten.");
                if ((bool)row["IsDefault"])
                {
                    defaults++;
                    if (!String.Equals(code, p.DefaultLogType, StringComparison.Ordinal))
                        throw new InvalidOperationException("Jenis log default tidak konsisten.");
                }
                p.LogTypes.Rows.Add(code, (string)row["Name"]);
            }
            if (defaults != 1 || !codes.Contains(p.DefaultLogType))
                throw new InvalidOperationException("Jenis log default tidak valid.");
            if (!String.Equals(scope[1].Trim(), p.CompanyID, StringComparison.Ordinal) ||
                !String.Equals(scope[2].Trim(), p.LocationID, StringComparison.Ordinal) ||
                !String.Equals(scope[3].Trim(), p.ProfitCenterNo, StringComparison.Ordinal))
                throw new InvalidOperationException("Organisasi login berubah. Muat ulang halaman.");
            return p;
        }

        private DailyLogPolicy BuildAllPolicy()
        {
            List<DailyLogPolicy> policies = new List<DailyLogPolicy>();
            foreach (string section in allowedSectionCodes.Where(x => x != "ALL").OrderBy(x => x, StringComparer.Ordinal))
            {
                DailyLogPolicy policy = LoadSectionPolicy(section);
                // Never build ALL from only a subset of authorized sections.
                if (policy == null) return null;
                policies.Add(policy);
            }
            DailyLogPolicy first = policies[0];
            HashSet<string> common = new HashSet<string>(first.LogTypes.Rows.Cast<DataRow>().Select(r => (string)r["Code"]), StringComparer.Ordinal);
            foreach (DailyLogPolicy item in policies.Skip(1)) common.IntersectWith(item.LogTypes.Rows.Cast<DataRow>().Select(r => (string)r["Code"]));
            if (common.Count == 0) return null;
            // ALL shows only the intersection. Form hints are conservative; writes use the actual member policy.
            DailyLogPolicy p = new DailyLogPolicy();
            p.SectionID = "ALL"; p.CompanyID = first.CompanyID; p.LocationID = first.LocationID; p.ProfitCenterNo = first.ProfitCenterNo;
            p.LogTypes = first.LogTypes.Clone();
            foreach (DataRow row in first.LogTypes.Rows) if (common.Contains((string)row["Code"])) p.LogTypes.ImportRow(row);
            DailyLogPolicy own = sectionPolicies[loginScope[4]];
            p.DefaultLogType = common.Contains(own.DefaultLogType) ? own.DefaultLogType : common.OrderBy(x => x, StringComparer.Ordinal).First();
            p.AllowWeekendBackfill = policies.All(x => x.AllowWeekendBackfill);
            p.AllowHolidayBackfill = policies.All(x => x.AllowHolidayBackfill);
            p.AllowMassLeaveBackfill = policies.All(x => x.AllowMassLeaveBackfill);
            p.AllowNightShift = policies.All(x => x.AllowNightShift);
            p.NightShiftCutoff = policies.Min(x => x.NightShiftCutoff);
            p.MaxDurationHours = policies.Min(x => x.MaxDurationHours);
            p.IsStatusRequired = policies.Any(x => x.IsStatusRequired);
            p.AllowOverlap = policies.All(x => x.AllowOverlap);
            return p;
        }

        // Batas struktur historis lintas hari, bukan batas bisnis konfigurasi baru.
        private const int HistoricalMaxDurationHours = 24;
        // Master diambil ulang setiap request. Jangan mengandalkan item yang dipulihkan ViewState.
        private readonly HashSet<string> activeLogCodes = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> allowedSectionCodes = new HashSet<string>(StringComparer.Ordinal);
        private string[] authorizedSectionItems = new string[0];

        private bool IsSectionDropdownCurrent()
        {
            return authorizedSectionItems.SequenceEqual(
                ddlSectionID.Items.Cast<ListItem>().Select(item => item.Value), StringComparer.Ordinal);
        }

        private void SynchronizeSectionDropdown()
        {
            if (String.IsNullOrEmpty(policySection) || !allowedSectionCodes.Contains(policySection))
                throw new InvalidOperationException("Section konfigurasi tidak sesuai dengan hak akses login.");

            bool stale = !IsSectionDropdownCurrent();
            bool changed = !String.Equals(ddlSectionID.SelectedValue, policySection, StringComparison.Ordinal);
            if (stale)
            {
                ddlSectionID.Items.Clear();
                foreach (string section in authorizedSectionItems)
                    ddlSectionID.Items.Add(new ListItem(section, section));
            }
            if (ddlSectionID.Items.FindByValue(policySection) == null)
                throw new InvalidOperationException("Section konfigurasi tidak ditemukan pada daftar HRD yang diizinkan.");
            ddlSectionID.SelectedValue = policySection;
            if (!initialContextPost && (stale || changed)) filterAdjusted = true;
        }
        private string SelectedLogType
        {
            get { return NormalizeLogType(ddlLogType.SelectedValue); }
        }

        // Satu resolver per request. Default berasal dari konfigurasi, bukan kode tetap.
        private void BindLogTypeDropdown()
        {
            DailyLogPolicy policy = GetDailyLogPolicy();
            DataTable types = policy.LogTypes;
            activeLogCodes.Clear();
            foreach (DataRow row in types.Rows)
            {
                string code = Convert.ToString(row["Code"]);
                if (code.Length == 0 || code.Length > 10 || !activeLogCodes.Add(code))
                    throw new InvalidOperationException("Jenis log konfigurasi tidak valid atau duplikat.");
            }
            ddlLogType.DataSource = types;
            ddlLogType.DataValueField = "Code";
            ddlLogType.DataTextField = "Name";
            ddlLogType.DataBind();
            ddlLogType.SelectedValue = policy.DefaultLogType;
            ddlLogType.Enabled = types.Rows.Count > 1;
            ddlLogType.ToolTip = policySection == "ALL" ? "ALL: hanya jenis log yang berlaku pada seluruh Section yang diizinkan. Pilih Section tertentu untuk aturan khusus." : "Jenis log sesuai Section yang dipilih.";
        }

        private bool IsLogTypeDropdownCurrent()
        {
            return ddlLogType.Items.Count == activeLogCodes.Count &&
                activeLogCodes.SetEquals(ddlLogType.Items.Cast<ListItem>().Select(item => item.Value));
        }

        private bool IsAllowedLogTypeSelection(string value)
        {
            return !String.IsNullOrEmpty(value) && value.Length <= 10 &&
                activeLogCodes.Contains(value) && ddlLogType.Items.FindByValue(value) != null;
        }

        private void SynchronizeLogTypeDropdown()
        {
            string selected = ddlLogType.SelectedValue ?? "";
            string posted = Request.Form[ddlLogType.UniqueID] ?? "";
            bool staleItems = !IsLogTypeDropdownCurrent();
            bool invalidSelected = !IsAllowedLogTypeSelection(selected);
            bool invalidPosted = posted.Length > 0 && !activeLogCodes.Contains(posted);
            string desired = GetDailyLogPolicy().DefaultLogType;
            if (!initialContextPost && !invalidPosted)
            {
                if (posted.Length > 0) desired = posted;
                else if (activeLogCodes.Contains(selected)) desired = selected;
            }
            if (staleItems) BindLogTypeDropdown();
            // Never populate the list from POST. Only select a code returned by policy.
            ddlLogType.SelectedValue = NormalizeLogType(desired);
            if (!initialContextPost && (staleItems || invalidSelected || invalidPosted ||
                !String.Equals(selected, desired, StringComparison.Ordinal)))
                filterAdjusted = true;
        }

        private string NormalizeLogType(string value)
        {
            value = (value ?? "").Trim();
            if (!IsAllowedLogTypeSelection(value))
            {
                // Server trace only; retain the original user-facing validation.
                Trace.Warn("LogAktivitas", "NormalizeLogType: Section=" + (policySection ?? "") +
                    ", ConfigID=" + (requestPolicy == null ? "none" : requestPolicy.ConfigID.ToString(CultureInfo.InvariantCulture)) +
                    ", Empty=" + (value.Length == 0).ToString() + ", Length=" + value.Length.ToString(CultureInfo.InvariantCulture) +
                    ", Active=" + activeLogCodes.Contains(value).ToString() +
                    ", InDropdown=" + (ddlLogType.Items.FindByValue(value) != null).ToString());
                throw new InvalidOperationException("Jenis log tidak diizinkan oleh konfigurasi.");
            }
            return value;
        }

        protected string StatusHelpText()
        {
            if (!OrganizationReady) return "";
            return GetDailyLogPolicy().IsStatusRequired
                ? "Wajib diisi, maksimum 200 karakter."
                : "Opsional, maksimum 200 karakter.";
        }

        private string LogTypeLabel(string value)
        {
            value = (value ?? "").Trim();
            ListItem item = ddlLogType.Items.FindByValue(value);
            return item == null ? value : item.Text;
        }

        private string SelectedLogTypeName
        {
            get
            {
                string code = SelectedLogType;
                ListItem item = ddlLogType.Items.FindByValue(code);
                return item == null ? code : item.Text;
            }
        }
        private bool SummaryOpen
        {
            get { return (bool)(ViewState["SummaryOpen"] ?? false); }
            set { ViewState["SummaryOpen"] = value; }
        }
        private const int SummaryPageSize = 10;
        private string SummarySearch
        {
            get { return (txtSummarySearch.Text ?? "").Trim(); }
            set { txtSummarySearch.Text = value ?? ""; }
        }
        private int SummaryPage
        {
            get { return Convert.ToInt32(ViewState["SummaryPage"] ?? 1, CultureInfo.InvariantCulture); }
            set { ViewState["SummaryPage"] = Math.Max(1, value); }
        }
        private string SelectedIso
        {
            get
            {
                // Datepicker menampilkan dd-MM-yyyy; tanggal tidak disimpan dalam ViewState.
                string raw = (txtPeriod.Text ?? "").Trim();
                if (raw.Length == 0 && !IsPostBack) return TodayIso;
                DateTime date;
                if (!DateTime.TryParseExact(raw, "dd-MM-yyyy", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out date))
                    throw new InvalidOperationException("Tanggal aktivitas tidak valid. Gunakan dd-MM-yyyy.");
                return AsIso(date);
            }
            set { txtPeriod.Text = ParseIso(value).ToString("dd-MM-yyyy", CultureInfo.InvariantCulture); }
        }
        private string ExpandedMemberId
        {
            get { return Convert.ToString(ViewState["ExpandedMemberId"] ?? ""); }
            set { ViewState["ExpandedMemberId"] = value; }
        }
        private int CurrentPage
        {
            get { return Convert.ToInt32(ViewState["CurrentPage"] ?? 1); }
            set { ViewState["CurrentPage"] = Math.Max(1, value); }
        }
        private string DetailMode
        {
            get { return Convert.ToString(ViewState["DetailMode"] ?? "view"); }
            set { ViewState["DetailMode"] = value; }
        }
        private int SelectedEntryId
        {
            get { return Convert.ToInt32(ViewState["SelectedEntryId"] ?? 0); }
            set { ViewState["SelectedEntryId"] = value; }
        }
        // Snapshot catatan saat Edit/Hapus dibuka; untuk mendeteksi update bersamaan.
        private DateTime OriginalStart
        {
            get { return (DateTime)(ViewState["OriginalStart"] ?? DateTime.MinValue); }
            set { ViewState["OriginalStart"] = value; }
        }
        private DateTime OriginalEnd
        {
            get { return (DateTime)(ViewState["OriginalEnd"] ?? DateTime.MinValue); }
            set { ViewState["OriginalEnd"] = value; }
        }
        private string OriginalActivity
        {
            get { return Convert.ToString(ViewState["OriginalActivity"] ?? ""); }
            set { ViewState["OriginalActivity"] = value; }
        }
        private string OriginalStatus
        {
            get { return Convert.ToString(ViewState["OriginalStatus"] ?? ""); }
            set { ViewState["OriginalStatus"] = value; }
        }
        private string OriginalLogType
        {
            get { return Convert.ToString(ViewState["OriginalLogType"] ?? ""); }
            set { ViewState["OriginalLogType"] = value; }
        }

        // TextBox saat Save, atau dari SQL saat membuka Edit. Tidak masuk ViewState.
        private bool draftInitialized;
        private string DraftStartDate = "";
        private string DraftEndDate = "";
        private string DraftStartTime = "";
        private string DraftEndTime = "";
        private string DraftActivity = "";
        private string DraftStatus = "";
        private static DateTime TodayDate
        {
            get
            {
                try
                {
                    TimeZoneInfo zone = TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time");
                    return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, zone).Date;
                }
                catch (TimeZoneNotFoundException) { return DateTime.UtcNow.AddHours(7).Date; }
                catch (InvalidTimeZoneException) { return DateTime.UtcNow.AddHours(7).Date; }
            }
        }
        private string TodayIso
        {
            get { return AsIso(TodayDate); }
        }
        private string TomorrowIso
        {
            get { return AsIso(TodayDate.AddDays(1)); }
        }
        private static string AsIso(DateTime date)
        {
            return date.ToString(IsoFormat, CultureInfo.InvariantCulture);
        }
        private static DateTime ParseIso(string text)
        {
            return DateTime.ParseExact(text, IsoFormat, CultureInfo.InvariantCulture);
        }

        protected override void OnInit(EventArgs e)
        {
            if (Context.User != null && Context.User.Identity != null && Context.User.Identity.IsAuthenticated)
                ViewStateUserKey = Context.User.Identity.Name;
            // OnInit rebuilds these lists on every authorized request. Do not let
            // an old empty/stale list overwrite them during LoadViewState.
            ddlSectionID.EnableViewState = false;
            ddlLogType.EnableViewState = false;
            base.OnInit(e);
            LinkButton bootstrap = ContextControl<LinkButton>("btnInitializeDailyLogContext");
            initialContextPost = String.Equals(Request.Form["__EVENTTARGET"], bootstrap.UniqueID, StringComparison.Ordinal);
            if (!IsPostBack)
            {
                waitingForBrowserContext = true;
                if (String.Equals(Request.HttpMethod, "POST", StringComparison.OrdinalIgnoreCase))
                {
                    contextStage = "not-postback";
                    contextMessage = "Server menerima POST tetapi WebForms tidak mengenalinya sebagai postback. Hubungi administrator.";
                }
                return;
            }
            if (!TryReadBrowserContext())
            {
                waitingForBrowserContext = true;
                return;
            }
            // The browser selection is only a hint: HRD authorizes the company.
            if (!BindSectionDropdown()) return;
            string postedSection = Request.Form[ddlSectionID.UniqueID];
            policySection = initialContextPost || String.IsNullOrEmpty(postedSection)
                ? SelectedSectionCode : postedSection.Trim();
            if (!allowedSectionCodes.Contains(policySection)) { policySection = loginScope[4]; filterAdjusted = true; }
            requestPolicy = policySection == "ALL" ? BuildAllPolicy() : LoadSectionPolicy(policySection);
            if (requestPolicy == null)
            {
                // An explicit missing Section (including ALL) stays empty.
                // Default ALL on initial GET may fall back to a configured authorized Section.
                bool defaultAll = initialContextPost && policySection == "ALL";
                bool noCommonLog = policySection == "ALL" && !configurationUnavailable;
                if (!defaultAll && !noCommonLog) return;

                policySection = loginScope[4];
                configurationUnavailable = false;
                requestPolicy = LoadSectionPolicy(policySection);
                filterAdjusted = true;

                if (requestPolicy == null && defaultAll)
                {
                    foreach (string section in allowedSectionCodes.Where(x => x != "ALL" && x != loginScope[4])
                        .OrderBy(x => x, StringComparer.Ordinal))
                    {
                        configurationUnavailable = false;
                        DailyLogPolicy available = LoadSectionPolicy(section);
                        if (available == null) continue;
                        policySection = section;
                        requestPolicy = available;
                        break;
                    }
                }
                if (requestPolicy == null) return;
                configurationUnavailable = false;
                sectionPolicies.Clear();
                sectionPolicies.Add(policySection, requestPolicy);
            }
            // Compare with the verified HRD assignment, not the MasterPage HiddenFields.
            if (!String.Equals(loginScope[1], requestPolicy.CompanyID, StringComparison.Ordinal) ||
                !String.Equals(loginScope[2], requestPolicy.LocationID, StringComparison.Ordinal) ||
                !String.Equals(loginScope[3], requestPolicy.ProfitCenterNo, StringComparison.Ordinal))
                throw new InvalidOperationException("Organisasi login berubah atau tidak sesuai. Login ulang.");
            ddlSectionID.SelectedValue = policySection;
            // Stable ordered snapshot of every resolved section and its allowed codes; catches changed rules/mapping.
            loginScope = loginScope.Concat(new string[] { policySection }).Concat(
                sectionPolicies.OrderBy(x => x.Key, StringComparer.Ordinal).SelectMany(x =>
                    new string[] { x.Key, x.Value.PolicyStamp }.Concat(x.Value.LogTypes.Rows.Cast<DataRow>().Select(r => (string)r["Code"])))).ToArray();
            BindLogTypeDropdown();
            // Restore an authorized posted log before LoadPostData, preventing a
            // spurious log-change event on every Save when it differs from default.
            string postedLog = Request.Form[ddlLogType.UniqueID];
            if (!initialContextPost && !String.IsNullOrEmpty(postedLog))
            {
                if (IsAllowedLogTypeSelection(postedLog)) ddlLogType.SelectedValue = postedLog;
                else filterAdjusted = true;
            }
        }

        // Semua event postback selesai sebelum Repeater dibentuk ulang.
        private enum BindTarget { None, Summary, Dashboard }
        private BindTarget pendingBind;

        protected override void OnPreRender(EventArgs e)
        {
            Panel shell = ContextControl<Panel>("pnlDailyLogContextShell");
            PlaceHolder dashboard = ContextControl<PlaceHolder>("phDailyLogReady");
            shell.Visible = waitingForBrowserContext;
            dashboard.Visible = !waitingForBrowserContext;
            shell.Attributes["data-la-auto"] = contextStage == "initial" ? "1" : "0";
            shell.Attributes["data-la-response"] = contextResponseId;
            shell.Attributes["data-la-stage"] = contextStage;
            ContextControl<Literal>("litDailyLogContextMessage").Text = contextMessage;
            if (!OrganizationReady)
            {
                RenderOrganizationUnavailable();
                base.OnPreRender(e);
                return;
            }
            bool sectionNeedsSync = !IsSectionDropdownCurrent() ||
                !String.Equals(SelectedSectionCode, policySection, StringComparison.Ordinal);
            if (sectionNeedsSync) SynchronizeSectionDropdown();
            if (sectionNeedsSync || !IsLogTypeDropdownCurrent() ||
                !IsAllowedLogTypeSelection(ddlLogType.SelectedValue))
            {
                ResetDetail();
                SummaryOpen = false;
                if (!IsLogTypeDropdownCurrent() || !IsAllowedLogTypeSelection(ddlLogType.SelectedValue))
                    BindLogTypeDropdown();
                ShowNotice("Data master berubah", "Muat ulang halaman untuk menggunakan jenis log dan section terbaru.", true);
                pendingBind = BindTarget.Dashboard;
            }
            string selectedCode = SelectedSectionCode;
            if (HasSectionChanged())
            {
                CurrentPage = 1;
                SummaryPage = 1;
                SummarySearch = "";
                SummaryOpen = false;
                ResetDetail();
                pendingBind = BindTarget.Dashboard;
            }
            ViewState["LastSectionID"] = selectedCode;

            // Izin organisasi bisa berubah walaupun dropdown tidak berubah.
            string[] previousScope = ViewState["LoginScope"] as string[];
            if (IsPostBack && (previousScope == null || !previousScope.SequenceEqual(loginScope)))
            {
                ResetDetail();
                SummaryOpen = false;
                CurrentPage = 1;
                SummaryPage = 1;
                SummarySearch = "";
                pendingBind = BindTarget.Dashboard;
            }
            ViewState["LoginScope"] = loginScope;
            BindLoginHeader();
            if (pendingBind == BindTarget.Dashboard)
                BindDashboardSafely();
            else if (pendingBind == BindTarget.Summary)
                BindSummarySafely();
            base.OnPreRender(e);
        }

        protected string FormatDate(string iso)
        {
            DateTime result;
            return DateTime.TryParseExact(iso, IsoFormat, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out result)
                ? result.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture) : "";
        }
        // PeopleSoft: gunakan HOL untuk Daily Log saat ini.
        // Jika Web.config tersedia, endpoint ini dapat dipindah ke appSettings.
        private const string HolidayApiBaseUrl = "http://meisaweb-svr.mulialand.co.id:8000/PSIGW/RESTListeningConnector/PSFT_HR/MG_HOLIDAY_SVC.v1/Type=";
        private enum HolidayType { HOL, MASS, ALL }
        private static readonly object HolidayCacheLock = new object();
        private DateTime? holidayWindowToday;
        private DateTime holidayWindowFrom;

        private static HashSet<DateTime> GetPeopleSoftHolidays(HolidayType type)
        {
            string key = "INSPEC.DailyLog.Holiday." + type.ToString();
            string errorKey = key + ".Retry";
            lock (HolidayCacheLock)
            {
                HashSet<DateTime> cached = HttpRuntime.Cache[key] as HashSet<DateTime>;
                if (cached != null) return cached;
                if (HttpRuntime.Cache[errorKey] != null)
                    throw new InvalidOperationException("Kalender libur sementara tidak tersedia.");

                try
                {
                    string filter = type == HolidayType.ALL ? "" : type.ToString();
                    HttpWebRequest request = (HttpWebRequest)WebRequest.Create(HolidayApiBaseUrl + filter);
                    request.Method = "GET";
                    request.Timeout = 5000;
                    request.ReadWriteTimeout = 5000;
                    request.AllowAutoRedirect = false;
                    XmlReaderSettings settings = new XmlReaderSettings();
                    settings.DtdProcessing = DtdProcessing.Prohibit;
                    settings.XmlResolver = null;
                    settings.MaxCharactersInDocument = 1000000;
                    HashSet<DateTime> dates = new HashSet<DateTime>();

                    using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
                    using (Stream stream = response.GetResponseStream())
                    using (XmlReader reader = XmlReader.Create(stream, settings))
                    {
                        XmlDocument xml = new XmlDocument();
                        xml.XmlResolver = null;
                        xml.Load(reader);
                        if (xml.DocumentElement == null || xml.DocumentElement.Name != "response")
                            throw new InvalidOperationException("Respons kalender PeopleSoft tidak valid.");

                        foreach (XmlNode row in xml.SelectNodes("/response/ROW_HOLIDAY"))
                        {
                            XmlNode typeNode = row.SelectSingleNode("TYPE");
                            XmlNode dateNode = row.SelectSingleNode("HOLIDAY_DATE");
                            XmlNode yearNode = row.SelectSingleNode("YEAR");
                            if (typeNode == null || dateNode == null || yearNode == null)
                                throw new InvalidOperationException("Struktur kalender PeopleSoft tidak lengkap.");
                            string rowType = typeNode.InnerText.Trim().ToUpperInvariant();
                            if (rowType != "HOL" && rowType != "MASS") continue;
                            if (type != HolidayType.ALL && rowType != filter) continue;

                            DateTime date;
                            int year;
                            if (!DateTime.TryParseExact(dateNode.InnerText.Trim(), IsoFormat,
                                CultureInfo.InvariantCulture, DateTimeStyles.None, out date) ||
                                !Int32.TryParse(yearNode.InnerText.Trim(), NumberStyles.None,
                                CultureInfo.InvariantCulture, out year) || date.Year != year)
                                throw new InvalidOperationException("Tanggal kalender PeopleSoft tidak valid.");
                            dates.Add(date.Date);
                        }
                    }
                    if (dates.Count == 0 && type != HolidayType.MASS)
                        throw new InvalidOperationException("Kalender libur PeopleSoft kosong.");

                    HttpRuntime.Cache.Insert(key, dates, null, DateTime.UtcNow.AddHours(6),
                        System.Web.Caching.Cache.NoSlidingExpiration);
                    return dates;
                }
                catch (Exception)
                {
                    // Jangan mengulang request yang gagal untuk setiap baris/pengguna.
                    HttpRuntime.Cache.Insert(errorKey, true, null, DateTime.UtcNow.AddMinutes(1),
                        System.Web.Caching.Cache.NoSlidingExpiration);
                    throw;
                }
            }
        }

        private static bool IsWeekend(DateTime date)
        {
            return date.DayOfWeek == DayOfWeek.Saturday || date.DayOfWeek == DayOfWeek.Sunday;
        }

        // Per request: hitung satu kali untuk dashboard dan validasi save/delete.
        private DateTime GetAllowedFrom(DateTime today)
        {
            today = today.Date;
            if (holidayWindowToday.HasValue && holidayWindowToday.Value == today)
                return holidayWindowFrom;
            holidayWindowToday = today;
            holidayWindowFrom = today; // fail closed
            DailyLogPolicy p = GetDailyLogPolicy();
            if (!p.AllowWeekendBackfill && !p.AllowHolidayBackfill && !p.AllowMassLeaveBackfill)
                return today;
            if (IsWeekend(today)) return today;
            try
            {
                // HOL menjadi referensi hari kerja dan cakupan tahun seperti baseline.
                // MASS hanya diminta bila diizinkan; daftar kosong MASS valid.
                HashSet<DateTime> holidays = GetPeopleSoftHolidays(HolidayType.HOL);
                HashSet<DateTime> mass = p.AllowMassLeaveBackfill
                    ? GetPeopleSoftHolidays(HolidayType.MASS) : new HashSet<DateTime>();
                HashSet<int> years = new HashSet<int>(holidays.Select(d => d.Year));
                if (!years.Contains(today.Year) || holidays.Contains(today) || mass.Contains(today))
                    return today;
                for (DateTime day = today.AddDays(-1); ; day = day.AddDays(-1))
                {
                    if (!years.Contains(day.Year)) break;
                    // Rentang harus kontinu; kategori nonaktif memutus rentang kecuali
                    // tanggal juga termasuk kategori lain yang aktif (mis. libur Sabtu).
                    bool allowed = (p.AllowWeekendBackfill && IsWeekend(day)) ||
                        (p.AllowHolidayBackfill && holidays.Contains(day)) ||
                        (p.AllowMassLeaveBackfill && mass.Contains(day));
                    if (!allowed) break;
                    holidayWindowFrom = day;
                }
            }
            catch (Exception ex)
            {
                Trace.Warn("HolidayAPI", "Gagal membaca kalender PeopleSoft", ex);
                holidayWindowFrom = today;
            }
            return holidayWindowFrom;
        }

        private bool NightGraceOpen(DateTime nowWib)
        {
            DailyLogPolicy p = GetDailyLogPolicy();
            return p.AllowNightShift && nowWib.TimeOfDay < p.NightShiftCutoff;
        }

        private bool IsNightShiftWindow(DateTime date, DateTime nowWib)
        {
            return date.Date == nowWib.Date.AddDays(-1) && NightGraceOpen(nowWib);
        }

        private bool IsAllowedActivityDate(DateTime date, DateTime today, DateTime allowedFrom)
        {
            return date.Date == ParseIso(SelectedIso).Date &&
                date.Date >= allowedFrom.Date && date.Date <= today.Date;
        }

        private bool IsAllowedActivity(DateTime start, DateTime end,
            DateTime nowWib, DateTime allowedFrom, bool enforceConfiguredDuration = true)
        {
            if (start.Date != ParseIso(SelectedIso).Date || end <= start ||
                end - start > TimeSpan.FromHours(enforceConfiguredDuration ? GetDailyLogPolicy().MaxDurationHours : HistoricalMaxDurationHours) ||
                end.Date > start.Date.AddDays(1)) return false;

            return IsAllowedActivityDate(start, nowWib.Date, allowedFrom) ||
                (IsNightShiftWindow(start, nowWib) && end.Date == nowWib.Date);
        }

        // Form kemarin boleh dibuka selama grace konfigurasi; jam aktual divalidasi saat Save.
        protected bool CanEditEntry(string startDate)
        {
            if (!OrganizationReady) return false;
            DateTime date;
            if (!DateTime.TryParseExact(startDate, IsoFormat, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out date)) return false;
            DateTime nowWib = DateTime.UtcNow.AddHours(7);
            if (date.Date != ParseIso(SelectedIso).Date || date.Date > nowWib.Date) return false;
            if (date.Date == nowWib.Date || IsNightShiftWindow(date, nowWib)) return true;
            return IsAllowedActivityDate(date, nowWib.Date, GetAllowedFrom(nowWib.Date));
        }

        // Binding lama aman, tetapi tidak memberikan toleransi shift malam.
        // Ubah kedua binding ASPX ke overload tiga parameter di bawah.
        protected bool CanEditDetailEntry(object startDate, object isCurrentMember)
        {
            return CanEditDetailEntry(startDate, startDate, isCurrentMember);
        }

        protected bool CanEditDetailEntry(object startDate, object endDate, object isCurrentMember)
        {
            if (!OrganizationReady) return false;
            DateTime start, end;
            if (isCurrentMember == null || isCurrentMember == DBNull.Value ||
                !Convert.ToBoolean(isCurrentMember, CultureInfo.InvariantCulture) ||
                !DateTime.TryParseExact(Convert.ToString(startDate), IsoFormat,
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out start) ||
                !DateTime.TryParseExact(Convert.ToString(endDate), IsoFormat,
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out end)) return false;

            DateTime nowWib = DateTime.UtcNow.AddHours(7);
            if (start.Date != ParseIso(SelectedIso).Date || start.Date > nowWib.Date) return false;
            if (start.Date == nowWib.Date) return true;
            if (IsNightShiftWindow(start, nowWib) && end.Date == nowWib.Date) return true;
            return IsAllowedActivityDate(start, nowWib.Date, GetAllowedFrom(nowWib.Date));
        }
        private void ShowNotice(string title, string message, bool error)
        {
            // Satu sumber notifikasi: Panel server ini sendiri menjadi floating card.
            // Tidak ada toast kedua di luar UpdatePanel, sehingga tidak terjadi style/posisi ganda.
            pnlNotice.Visible = true;
            pnlNotice.CssClass = error
                ? "la-float-notice la-float-notice-error"
                : "la-float-notice la-float-notice-success";

            if (String.IsNullOrWhiteSpace(title))
                title = error ? "Tidak dapat diproses" : "Berhasil";

            lblNoticeTitle.Text = title;
            litNotice.Text = message ?? "";

            // Error sedikit lebih lama agar mudah dibaca. Tanpa JS, card tetap terlihat dan bisa ditutup.
            ScriptManager.RegisterStartupScript(
                upLogAktivitas, upLogAktivitas.GetType(),
                "laNotice_" + Guid.NewGuid().ToString("N"),
                "if(window.laScheduleNoticeHide){laScheduleNoticeHide(" +
                (error ? "6000" : "3000") + ");}",
                true);
        }
        private void ClearNotice()
        {
            pnlNotice.Visible = false;
            lblNoticeTitle.Text = "";
            litNotice.Text = "";
        }
        protected void btnDismissNotice_Click(object sender, EventArgs e) { ClearNotice(); }


        private static DataTable ReadDailyLogLoginRows(string loginSql)
        {
            DataTable rows;
            using (WAL.BR.CF br = new WAL.BR.CF())
            {
                rows = br.EQuery(
                    "SELECT e.SectionID, e.ProfitCenterNo, e.CompanyID, e.LocationID, " +
                    "       u.UserID AS InspecUserID, u.SectionList, " +
                    "       CAST(CASE WHEN EXISTS ( " +
                    "           SELECT 1 FROM dbo.Syswebuser swu " +
                    "           WHERE swu.employeeid = e.EmployeeID " +
                    "             AND swu.IsActive = 1 " +
                    "             AND ISNULL(swu.IsInspecSpv, 0) = 1 " +
                    "       ) AND NOT EXISTS ( " +
                    "           SELECT 1 FROM dbo.Syswebuser swu0 " +
                    "           WHERE swu0.employeeid = e.EmployeeID AND swu0.IsActive = 1 " +
                    "             AND ISNULL(swu0.IsInspecSpv, 0) = 0 " +
                    "       ) THEN 1 ELSE 0 END AS bit) AS IsInspecSpv " +
                    "FROM dbo.M_HRD_Employee e " +
                    "LEFT JOIN dbo.inspec_user u ON u.UserID = e.EmployeeID AND u.IsActive = 1 " +
                    "WHERE e.EmployeeID = '" + loginSql + "' " +
                    " AND e.TerminationDate='' " +
                    "  AND EXISTS (SELECT 1 FROM dbo.Syswebuser sw " +
                    "              WHERE sw.employeeid = e.EmployeeID AND sw.IsActive = 1);");
            }
            if (rows == null)
                throw new InvalidOperationException("Data organisasi HRD tidak dapat dimuat.");
            return rows;
        }

        private static DataTable ReadDailyLogAllowedSectionRows(string loginSql, string companySql, string locationSql)
        {
            DataTable actual;
            using (WAL.BR.CF br = new WAL.BR.CF())
            {
                actual = br.EQuery(
                    "SELECT DISTINCT LTRIM(RTRIM(m.SectionID)) AS SectionID " +
                    "FROM dbo.M_HRD_Employee e " +
                    // TEMP: AND m.LocationID=e.LocationID (tidak membatasi anggota per lokasi).
                    "JOIN dbo.M_HRD_Employee m ON m.CompanyID=e.CompanyID AND m.ProfitCenterNo=e.ProfitCenterNo " +
                    "JOIN dbo.inspec_user u ON u.UserID=e.EmployeeID AND u.IsActive=1 " +
                    "WHERE e.EmployeeID='" + loginSql + "' AND e.CompanyID='" + companySql + "' AND e.LocationID='" + locationSql + "' AND e.TerminationDate='' AND m.TerminationDate='' " +
                    "AND (SELECT COUNT(1) FROM dbo.M_HRD_Employee me WHERE me.EmployeeID=m.EmployeeID AND me.CompanyID=m.CompanyID AND me.TerminationDate='')=1 " +
                    "AND NULLIF(LTRIM(RTRIM(m.LocationID)), '') IS NOT NULL AND LEN(LTRIM(RTRIM(m.LocationID)))<=3 " +
                    "AND NULLIF(LTRIM(RTRIM(m.SectionID)), '') IS NOT NULL " +
                    "AND CHARINDEX(';' + LTRIM(RTRIM(m.SectionID)) + ';', ';' + REPLACE(REPLACE(REPLACE(REPLACE(ISNULL(u.SectionList,''),' ',''),CHAR(9),''),CHAR(13),''),CHAR(10),'') + ';')>0 " +
                    "ORDER BY SectionID;");
            }
            if (actual == null) throw new InvalidOperationException("Data Section organisasi tidak tersedia.");
            return actual;
        }

        private bool BindSectionDropdown()
        {
            DataTable rows;
            // HiddenFields are client input. Use the existing authenticated server identity.
            string employeeId = (GFC.TryCurrentEmployeeID() ?? "").Trim();
            if (employeeId.Length == 0)
                throw new Exception(WAL.GF.MSG_ACCESS_DENIED);
            string loginSql = SafeSqlLiteral(employeeId, 10, "Login");
            // Company dari browser harus cocok dengan HRD login; Location HRD tetap berasal dari record aktif yang unik.
            string selectedCompany = selectedCompanyId;
            string selectedLocation = selectedLocationId;
            if (selectedCompany.Length == 0 || selectedCompany.Length > 10 ||
                selectedLocation.Length == 0 || selectedLocation.Length > 3) return false;

            rows = ReadDailyLogLoginRows(loginSql);

            DataRow row = null;
            foreach (DataRow candidate in rows.Rows)
            {
                string candidateCompany = Convert.ToString(candidate["CompanyID"]).Trim();
                // Company Scope: Location Master boleh berbeda dari Location HRD login.
                // string candidateLocation = Convert.ToString(candidate["LocationID"]).Trim();
                // Perbandingan candidateLocation dan selectedLocation sengaja dinonaktifkan.
                if (!String.Equals(candidateCompany, selectedCompany, StringComparison.Ordinal)) continue;
                // Never arbitrarily choose among multiple matching active assignments.
                if (row != null) return false;
                row = candidate;
            }
            if (row == null || rows.Rows.Count != 1) return false; // existing Company Scope requires one active login assignment overall

            string company = Convert.ToString(row["CompanyID"]).Trim();
            string location = Convert.ToString(row["LocationID"]).Trim();
            // Master Profit Center is server-side login profile data, not a browser field.
            // HRD remains the authority for Section and the verified organization assignment.
            string masterProfitCenter = (Master.Mn_ProfitCenterNo ?? "").Trim();
            string hrdProfitCenter = Convert.ToString(row["ProfitCenterNo"]).Trim();
            string profitCenter = masterProfitCenter.Length > 0 ? masterProfitCenter : hrdProfitCenter;
            if (masterProfitCenter.Length > 0 &&
                !String.Equals(masterProfitCenter, hrdProfitCenter, StringComparison.Ordinal))
            {
                organizationUnavailableReason = "Profit Center pada MasterPage tidak sesuai dengan organisasi HRD login. Silakan hubungi administrator.";
                return false;
            }
            if (company.Length == 0 || company.Length > 10 || location.Length == 0 || location.Length > 3 ||
                profitCenter.Length == 0 || profitCenter.Length > 20) return false;
            string companySql = SafeSqlLiteral(company, 10, "CompanyID HRD");
            string locationSql = SafeSqlLiteral(location, 3, "LocationID HRD");
            // The SQL resolver independently verifies this assignment and its Profit Center.
            SafeSqlLiteral(profitCenter, 20, "Profit Center HRD");
            bool isSupervisor = Convert.ToBoolean(row["IsInspecSpv"], CultureInfo.InvariantCulture);
            string ownSection = Convert.ToString(row["SectionID"]).Trim();
            if (ownSection.Length == 0 || ownSection.Length > 50 ||
                ownSection.Equals("ALL", StringComparison.OrdinalIgnoreCase)) return false;
            bool hasInspecUser = row["InspecUserID"] != DBNull.Value;
            // Display and resolve the same verified Profit Center for this request.
            loginProfitCenter = HeaderText(profitCenter);
            loginScope = new string[] { employeeId, company, location, profitCenter, ownSection,
                isSupervisor.ToString(), hasInspecUser.ToString(),
                Convert.ToString(row["SectionList"]) };

            // Resolve only real sections in the supervisor's authorized current organization.
            // SectionList is a list of permissions, not a list of active organization records.
            ddlSectionID.Items.Clear();
            allowedSectionCodes.Clear();
            if (isSupervisor && hasInspecUser)
            {
                DataTable actual = ReadDailyLogAllowedSectionRows(loginSql, companySql, locationSql);
                foreach (DataRow member in actual.Rows)
                {
                    string section = Convert.ToString(member["SectionID"]).Trim();
                    if (section.Length == 0 || section.Equals("ALL", StringComparison.OrdinalIgnoreCase)) continue;
                    if (section.Length > 50) throw new InvalidOperationException("SectionID master melebihi 50 karakter.");
                    if (allowedSectionCodes.Add(section)) ddlSectionID.Items.Add(new ListItem(section, section));
                }
            }

            // Login sendiri tetap boleh dilihat oleh kedua role.
            if (!String.IsNullOrWhiteSpace(ownSection) && !ownSection.Equals("ALL", StringComparison.OrdinalIgnoreCase) &&
                allowedSectionCodes.Add(ownSection))
                ddlSectionID.Items.Add(new ListItem(ownSection, ownSection));

            int sectionCount = ddlSectionID.Items.Count;
            if (sectionCount == 0) return false;

            if (isSupervisor && sectionCount > 1)
            {
                ddlSectionID.Items.Insert(0, new ListItem("ALL", "ALL"));
                allowedSectionCodes.Add("ALL");
            }
            authorizedSectionItems = ddlSectionID.Items.Cast<ListItem>().Select(item => item.Value).ToArray();
            ddlSectionID.SelectedIndex = 0;
            ddlSectionID.Enabled = isSupervisor && sectionCount > 1;
            ddlSectionID.Visible = true;
            return true;
        }

        // Existing controls only: no designer, MasterPage, Session, API or bootstrap changes.
        private void SetOrganizationControls(bool ready)
        {
            // Allow switching authorized Sections even if the selected Section has no config.
            ddlSectionID.Enabled = (ready || (configurationUnavailable && loginScope != null))
                && allowedSectionCodes.Contains("ALL");
            ddlLogType.Enabled = ready && activeLogCodes.Count > 1;
            txtPeriod.Enabled = ready;
            btnPeriodChanged.Enabled = ready;
            btnPrevious.Enabled = ready;
            btnToday.Enabled = ready;
            btnNext.Enabled = ready;
            txtSearch.Enabled = ready;
            btnSearch.Enabled = ready;
            ddlStatus.Enabled = ready;
            ddlPageSize.Enabled = ready;
            btnSummary.Enabled = ready;
            btnDownloadExcel.Enabled = ready;
            // Pager buttons are recalculated by BindDashboard; do not override valid pagination.
        }

        private void RenderOrganizationUnavailable()
        {
            // No policy-dependent work, no old data or pending writes.
            ResetDetail();
            SummaryOpen = false;
            CurrentPage = 1;
            SummaryPage = 1;
            SummarySearch = "";
            txtSearch.Text = "";
            ViewState.Remove("LoginScope");
            ViewState.Remove("DashboardContext");
            ViewState.Remove("LastSectionID");
            pendingBind = BindTarget.None;
            if (configurationUnavailable && loginScope != null &&
                ddlSectionID.Items.FindByValue(policySection ?? "") != null)
                ddlSectionID.SelectedValue = policySection;
            else
                ddlSectionID.Items.Clear();
            ddlLogType.Items.Clear();
            SetOrganizationControls(false);
            SelectedIso = TodayIso;
            txtPeriod.Attributes["data-server-date"] = txtPeriod.Text;
            txtPeriod.Attributes["data-end-date"] = FormatDate(TomorrowIso);
            lblDateCaption.Text = TodayDate.ToString("dddd, dd MMMM yyyy", new CultureInfo("id-ID"));
            litProfitCenterNo.Text = configurationUnavailable && loginScope != null ? loginProfitCenter : "-";
            rptMembers.DataSource = new DataTable();
            rptMembers.DataBind();
            rptPages.DataSource = new DataTable();
            rptPages.DataBind();
            rptSummary.DataSource = new DataTable();
            rptSummary.DataBind();
            pnlSummary.Visible = false;
            lblTotalMembers.Text = "-";
            lblCompletedMembers.Text = "-";
            lblPendingMembers.Text = "-";
            lblRange.Text = configurationUnavailable
                ? "Data tidak tersedia. Konfigurasi Daily Log belum tersedia atau tidak unik. Silakan hubungi administrator."
                : (String.IsNullOrEmpty(organizationUnavailableReason)
                    ? "Data tidak tersedia. Silakan hubungi administrator."
                    : organizationUnavailableReason);
            btnPagePrevious.Enabled = false;
            btnPageNext.Enabled = false;
            ClearNotice();
        }

        private string SelectedSectionSql
        {
            get
            {
                // SQL uses the same authorized section as the resolved request policy.
                // The dropdown is presentation only; it is not the source of authorization.
                string chosen = policySection ?? "";
                if (!OrganizationReady || !allowedSectionCodes.Contains(chosen) ||
                    !String.Equals(requestPolicy.SectionID, chosen, StringComparison.Ordinal))
                    throw new InvalidOperationException("Section konfigurasi tidak sesuai dengan hak akses login.");
                return SafeSqlLiteral(chosen, 50, "Section ID");
            }
        }

        private string SelectedSectionCode
        {
            get { return (ddlSectionID.SelectedValue ?? "").Trim(); }
        }

        private bool HasSectionChanged()
        {
            return IsPostBack && !String.Equals(
                Convert.ToString(ViewState["LastSectionID"] ?? "ALL"),
                SelectedSectionCode, StringComparison.Ordinal);
        }

        // Simpan hanya identitas filter terakhir, bukan data aktivitas.
        private string[] GetDashboardContext()
        {
            return new string[] { SelectedIso, SelectedLogType, SelectedSectionCode,
                ddlStatus.SelectedValue, ddlPageSize.SelectedValue,
                (txtSearch.Text ?? "").Trim(), CurrentPage.ToString(CultureInfo.InvariantCulture),
                TodayIso, NightGraceOpen(DateTime.UtcNow.AddHours(7)).ToString() }.Concat(loginScope).ToArray();
        }

        private void SafeBindSummary()
        {
            if (pendingBind == BindTarget.None) pendingBind = BindTarget.Summary;
        }

        private void SafeBind()
        {
            pendingBind = BindTarget.Dashboard;
        }

        private void BindSummarySafely()
        {
            try
            {
                string[] previous = ViewState["DashboardContext"] as string[];
                if (previous == null || !previous.SequenceEqual(GetDashboardContext()) ||
                    !String.IsNullOrEmpty(ExpandedMemberId))
                {
                    BindDashboardSafely();
                    return;
                }
                BindSummary();
            }
            catch (Exception ex)
            {
                Trace.Warn("LogAktivitas", "Bind summary gagal", ex);
                // Jangan tampilkan hasil lama dengan filter baru.
                SummaryOpen = false;
                pnlSummary.Visible = false;
                rptSummary.DataSource = new DataTable();
                rptSummary.DataBind();
                ShowNotice("Data belum dapat dimuat", "Terjadi kendala saat mengambil ringkasan aktivitas. Silakan buka kembali.", true);
            }
        }

        private void BindDashboardSafely()
        {
            ViewState.Remove("DashboardContext");
            try
            {
                BindDashboard();
            }
            catch (Exception ex)
            {
                Trace.Warn("LogAktivitas", "Bind gagal", ex);
                ShowNotice("Data belum dapat dimuat", ex is InvalidOperationException ? ex.Message : "Terjadi kendala saat mengambil data. Silakan coba lagi.", true);
                rptMembers.DataSource = new DataTable();
                rptMembers.DataBind();
                rptPages.DataSource = new DataTable();
                rptPages.DataBind();
                SummaryOpen = false;
                pnlSummary.Visible = false;
                rptSummary.DataSource = new DataTable();
                rptSummary.DataBind();
                lblTotalMembers.Text = "-";
                lblCompletedMembers.Text = "-";
                lblPendingMembers.Text = "-";
                lblRange.Text = "Data belum tersedia";
                btnPagePrevious.Enabled = false;
                btnPageNext.Enabled = false;
                ResetDetail();
            }
        }

        private void RunAndBind(Action action)
        {
            RunAndBind(action, SafeBind);
        }

        private void RunAndBind(Action action, Action bind)
        {
            if (!OrganizationReady || organizationChanged) return;
            ClearNotice();

            try
            {
                action();
            }
            catch (Exception ex)
            {
                Trace.Warn("LogAktivitas", "Aksi gagal", ex);

                if (ex is InvalidOperationException &&
                    ex.Message.StartsWith(
                        "Tanggal aktivitas tidak valid",
                        StringComparison.Ordinal))
                {
                    SelectedIso = TodayIso;
                }

                string message = "Tidak dapat memproses aktivitas. Silakan coba lagi.";

                if (ex is InvalidOperationException)
                {
                    message = ex.Message;
                }
                else
                {
                    Exception current = ex;
                    while (current != null)
                    {
                        SqlException sqlEx = current as SqlException;
                        if (sqlEx != null)
                        {
                            foreach (SqlError error in sqlEx.Errors)
                            {
                                // RAISERROR validasi bisnis dari SQL
                                if (error.Number == 50000)
                                {
                                    message = error.Message;
                                    break;
                                }
                                // SQL timeout
                                if (error.Number == -2)
                                {
                                    message = "Proses terlalu lama. Silakan coba kembali.";
                                }
                            }
                            break;
                        }
                        current = current.InnerException;
                    }
                }
                ShowNotice("Tindakan gagal", message, true);
                SafeBind();
                return;
            }
            bind();
        }


        // --------------------------------------------------------------
        // BIND TABEL: langsung DataTable, tidak ada ActivityDashboard.
        // --------------------------------------------------------------

        // Field hanya hidup selama satu HTTP request, bukan Session/ViewState.
        private string loginProfitCenter;
        private string organizationUnavailableReason;
        private string[] loginScope;

        private void BindLoginHeader()
        {
            // asp:Literal Mode=Encode di ASPX menghindari injeksi markup dari data HRD.
            litProfitCenterNo.Text = loginProfitCenter;
        }

        private static string HeaderText(object value)
        {
            string text = Convert.ToString(value).Trim();
            return text.Length == 0 ? "\u2014" : text;
        }

        protected void btnSummary_Click(object sender, EventArgs e)
        {
            // Jika detail terbuka, dashboard perlu dibind ulang untuk menutup editor/detail.
            Action bind = String.IsNullOrEmpty(ExpandedMemberId)
                ? (Action)SafeBindSummary : SafeBind;
            RunAndBind(delegate
            {
                SummaryPage = 1;
                SummarySearch = "";
                txtSummarySearch.Text = "";
                SummaryOpen = true;
                ResetDetail();
            }, bind);
        }

        protected void ddlSectionID_SelectedIndexChanged(object sender, EventArgs e)
        {
            // Perubahan section diproses satu kali di OnPreRender agar
            // peralihan kembali ke ALL tetap memuat ulang dashboard.
        }
        protected void btnCloseSummary_Click(object sender, EventArgs e)
        {
            RunAndBind(delegate { SummaryOpen = false; SummaryPage = 1; }, SafeBindSummary);
        }
        protected void btnSummarySearch_Click(object sender, EventArgs e)
        {
            RunAndBind(delegate
            {
                SummarySearch = (txtSummarySearch.Text ?? "").Trim();
                if (SummarySearch.Length > 100) SummarySearch = SummarySearch.Substring(0, 100);
                SummaryPage = 1;
                SummaryOpen = true;
            }, SafeBindSummary);
        }
        protected void ddlLogType_SelectedIndexChanged(object sender, EventArgs e)
        {
            RunAndBind(delegate
            {
                // Nilai dropdown dipulihkan dari request oleh Web Forms.
                SummaryPage = 1;
                SummarySearch = "";
                CurrentPage = 1;
                ResetDetail();
            });
        }
        protected void btnSummaryPrev_Click(object sender, EventArgs e)
        {
            RunAndBind(delegate
            {
                SummaryOpen = true;
                SummaryPage = Math.Max(1, SummaryPage - 1);
            }, SafeBindSummary);
        }
        protected void btnSummaryNext_Click(object sender, EventArgs e)
        {
            RunAndBind(delegate
            {
                SummaryOpen = true;
                SummaryPage = SummaryPage + 1;
            }, SafeBindSummary);
        }

        private void BindSummary()
        {
            pnlSummary.Visible = SummaryOpen;
            if (!SummaryOpen) return;

            string keyword = (SummarySearch ?? "").Trim();
            if (keyword.Length > 100) keyword = keyword.Substring(0, 100);
            txtSummarySearch.Text = keyword;

            int total, page, maxPage;
            DataTable summary = GetSummaryActivityData(false, out total, out page, out maxPage);
            SummaryPage = page;

            int first = total == 0 ? 0 : (page - 1) * SummaryPageSize + 1;
            int last = Math.Min(total, page * SummaryPageSize);
            lblSummaryTitle.Text = "Detail " + SelectedLogTypeName;
            lblSummaryDate.Text = "Tanggal " + FormatDate(SelectedIso);
            lblSummaryRange.Text = total == 0 ? "0 aktivitas ditemukan" : String.Format(CultureInfo.GetCultureInfo("id-ID"),
                                                                                        "Menampilkan {0}-{1} dari {2} aktivitas", first, last, total);
            lblSummaryPage.Text = String.Format(CultureInfo.InvariantCulture, "{0} / {1}", page, maxPage);
            btnSummaryPrev.Enabled = page > 1;
            btnSummaryNext.Enabled = page < maxPage;
            rptSummary.DataSource = summary;
            rptSummary.DataBind();
            lblSummaryEmpty.Visible = total == 0;
            lblSummaryEmpty.Text = keyword.Length > 0 ? "Tidak ditemukan aktivitas yang cocok."
                                   : "Belum ada aktivitas " + SelectedLogTypeName + " pada tanggal ini.";
        }

        // Ketiga query baca memakai alias loginEmp, member, iu yang sama.
        // Pencatat header sengaja tidak dijadikan filter READ: aktivitas tetap lintas supervisor.
        private string MemberAccessSql(string sectionSql)
        {
            return MemberAccessSql(GetDailyLogPolicy(), sectionSql);
        }

        private static string MemberAccessSql(DailyLogPolicy p, string sectionSql)
        {
            return " AND loginEmp.CompanyID = '" + SafeSqlLiteral(p.CompanyID, 10, "CompanyID") + "' " +
                " AND loginEmp.LocationID = '" + SafeSqlLiteral(p.LocationID, 3, "LocationID") + "' " +
                " AND loginEmp.ProfitCenterNo = '" + SafeSqlLiteral(p.ProfitCenterNo, 20, "ProfitCenterNo") + "' " +
                " AND loginEmp.TerminationDate = '' AND member.TerminationDate = '' " +
                // TEMP: AND member.LocationID=loginEmp.LocationID
                " AND member.CompanyID=loginEmp.CompanyID AND member.ProfitCenterNo=loginEmp.ProfitCenterNo " +
                " AND NULLIF(LTRIM(RTRIM(member.LocationID)), '') IS NOT NULL AND LEN(LTRIM(RTRIM(member.LocationID)))<=3 " +
                " AND (SELECT COUNT(1) FROM dbo.M_HRD_Employee le WHERE le.EmployeeID=loginEmp.EmployeeID AND le.TerminationDate='')=1 " +
                " AND (SELECT COUNT(1) FROM dbo.M_HRD_Employee me WHERE me.EmployeeID=member.EmployeeID AND me.CompanyID=member.CompanyID AND me.TerminationDate='')=1 " +
                " AND EXISTS (SELECT 1 FROM dbo.Syswebuser sw " +
                " WHERE sw.employeeid = loginEmp.EmployeeID AND sw.IsActive = 1) " +
                " AND (member.EmployeeID = loginEmp.EmployeeID OR ( " +
                " EXISTS (SELECT 1 FROM dbo.Syswebuser swu " +
                " WHERE swu.employeeid = loginEmp.EmployeeID AND swu.IsActive = 1 AND ISNULL(swu.IsInspecSpv, 0) = 1) " +
                " AND NOT EXISTS (SELECT 1 FROM dbo.Syswebuser swu0 " +
                " WHERE swu0.employeeid = loginEmp.EmployeeID AND swu0.IsActive = 1 AND ISNULL(swu0.IsInspecSpv, 0) = 0) " +
                // TEMP: AND member.LocationID = loginEmp.LocationID
                " AND member.CompanyID = loginEmp.CompanyID " +
                " AND member.ProfitCenterNo = loginEmp.ProfitCenterNo " +
                " AND ((iu.UserID IS NULL AND member.SectionID = loginEmp.SectionID) OR ( " +
                " iu.UserID IS NOT NULL AND (SELECT COUNT(1) FROM dbo.inspec_user u " +
                " WHERE u.UserID = loginEmp.EmployeeID AND u.IsActive = 1) = 1 " +
                " AND NULLIF(LTRIM(RTRIM(member.SectionID)), '') IS NOT NULL " +
                " AND CHARINDEX(';' + LTRIM(RTRIM(member.SectionID)) + ';', " +
                " ';' + REPLACE(REPLACE(REPLACE(REPLACE(ISNULL(iu.SectionList, ''), ' ', ''), CHAR(9), ''), CHAR(13), ''), CHAR(10), '') + ';') > 0)))) " +
                " AND ('" + sectionSql + "' = 'ALL' OR member.SectionID = '" + sectionSql + "') ";
        }

        private DataTable GetSummaryActivityData(bool exportAll, out int total, out int actualPage, out int maxPage)
        {
            // Preserve the existing authorized dashboard filters.
            string sectionSql = SelectedSectionSql;
            return GetSummaryActivityDataCore(exportAll, ParseIso(SelectedIso), loginScope[0],
                SelectedLogType, sectionSql, GetDailyLogPolicy(), SummarySearch,
                SummaryPage, out total, out actualPage, out maxPage);
        }

        private static DataTable GetSummaryActivityDataCore(bool exportAll, DateTime date,
            string loginId, string logType, string sectionSql, DailyLogPolicy policy,
            string keyword, int requestedPage, out int total, out int actualPage, out int maxPage)
        {
            date = date.Date;
            if (date > TodayDate.AddDays(1))
                throw new InvalidOperationException("Tanggal aktivitas maksimal besok.");
            string period = date.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
            string loginSql = SafeSqlLiteral(loginId, 10, "Login");
            string typeSql = SafeSqlLiteral(logType, 10, "Jenis log");

            keyword = (keyword ?? "").Trim();
            if (keyword.Length > 100)
                keyword = keyword.Substring(0, 100);

            string keywordSql = keyword.Length == 0 ? "" : SafeSqlLiteral(keyword, 100, "Pencarian aktivitas");

            int pageSize = SummaryPageSize;
            requestedPage = Math.Max(1, requestedPage);

            string sql =
                "WITH Numbered AS ( " +
                "    SELECT d.StartDateTime, d.EndDateTime, " +
                "           ISNULL(m.Name, d.EmployeeID) AS FullName, " +
                "           m.ProfitCenterNo, m.SectionID, " +
                "           d.Activity, d.Status, " +
                "           d.EntryUser, d.EntryDate, d.UpdateUser, d.UpdateDate, d.Id AS ActivityId " +
                (exportAll ? "" : ", ROW_NUMBER() OVER (ORDER BY d.StartDateTime, d.Id) AS RowNum ") +
                "    FROM dbo.Inspec_T_DailyLog_Hd h " +
                "    INNER JOIN dbo.Inspec_T_DailyLog_Dt d ON d.Idhd = h.Id AND d.IsActive = 1 " +
                "    LEFT JOIN dbo.m_hrd_employee m ON m.EmployeeID = d.EmployeeID " +
                "        AND m.CompanyID = h.CompanyID AND m.LocationID = h.LocationID AND m.TerminationDate = '' " +
                "    WHERE h.PeriodDate = CONVERT(date, '" + period + "', 112) " +
                "      AND d.LogType = '" + typeSql + "' " +
                // Validasi member dan hak akses section
                "      AND EXISTS ( " +
                "          SELECT 1 " +
                "          FROM dbo.m_hrd_employee loginEmp " +
                "          INNER JOIN dbo.m_hrd_employee member " +
                "              ON member.EmployeeID = d.EmployeeID " +
                // Ambil SectionList apabila login terdaftar di inspec_user
                "          OUTER APPLY ( " +
                "              SELECT TOP (1) u.UserID, u.SectionList " +
                "              FROM dbo.inspec_user u " +
                "              WHERE u.UserID = loginEmp.EmployeeID " +
                "                AND u.IsActive = 1 " +
                "          ) iu " +
                "          WHERE loginEmp.EmployeeID = '" + loginSql + "' " +
                MemberAccessSql(policy, sectionSql) +
                " AND h.CompanyID = member.CompanyID AND h.LocationID = member.LocationID " +
                "      ) " +
                // Pencarian nama, NIK, aktivitas, dan status
                "      AND (N'" + keywordSql + "' = N'' " +
                "           OR CHARINDEX(N'" + keywordSql + "', ISNULL(m.Name, N'')) > 0 " +
                "           OR CHARINDEX(N'" + keywordSql + "', d.EmployeeID) > 0 " +
                "           OR CHARINDEX(N'" + keywordSql + "', ISNULL(d.Activity, N'')) > 0 " +
                "           OR CHARINDEX(N'" + keywordSql + "', ISNULL(d.Status, N'')) > 0) " +
                ") " +
                (exportAll ? "" :
                ", Totals AS ( " +
                "    SELECT COUNT(1) AS TotalRows FROM Numbered " +
                "), Pages AS ( " +
                "    SELECT TotalRows, " +
                "           CASE WHEN TotalRows = 0 THEN 1 " +
                "                ELSE (TotalRows + " + (pageSize - 1) + ") / " + pageSize + " " +
                "           END AS MaxPage " +
                "    FROM Totals " +
                "), PageInfo AS ( " +
                "    SELECT TotalRows, MaxPage, " +
                "           CASE WHEN " + requestedPage + " > MaxPage " +
                "                THEN MaxPage ELSE " + requestedPage + " END AS PageNo " +
                "    FROM Pages " +
                ") ") +
                "SELECT " +
                (exportAll ? "" : "p.TotalRows, p.PageNo, p.MaxPage, n.RowNum, ") +
                "       n.StartDateTime, n.EndDateTime, " +
                "       n.FullName, n.ProfitCenterNo, n.SectionID, n.Activity, n.Status, " +
                "       CASE WHEN NULLIF(LTRIM(RTRIM(n.EntryUser)), '') IS NULL THEN N'' " +
                "            ELSE ISNULL(entryEmp.Name, N'Nama tidak ditemukan') END AS EntryUserName, " +
                "       n.EntryDate, " +
                "       CASE WHEN NULLIF(LTRIM(RTRIM(n.UpdateUser)), '') IS NULL THEN N'' " +
                "            ELSE ISNULL(updateEmp.Name, N'Nama tidak ditemukan') END AS UpdateUserName, " +
                "       n.UpdateDate " +
                (exportAll ? "FROM Numbered n " :
                "FROM PageInfo p LEFT JOIN Numbered n ON n.RowNum BETWEEN ((p.PageNo - 1) * " + pageSize + " + 1) AND (p.PageNo * " + pageSize + ") ") +
                // Lookup nama pencatat/pengubah tanpa memfilter karyawan historis.
                // Agregat memastikan lookup tidak menggandakan baris aktivitas.
                "OUTER APPLY ( " +
                "    SELECT CASE WHEN COUNT(DISTINCT NULLIF(LTRIM(RTRIM(e.Name)), N'')) > 1 " +
                "                THEN N'Nama tidak unik' " +
                "                ELSE MAX(NULLIF(LTRIM(RTRIM(e.Name)), N'')) END AS Name " +
                "    FROM dbo.M_HRD_Employee e WHERE e.EmployeeID = n.EntryUser " +
                ") entryEmp " +
                "OUTER APPLY ( " +
                "    SELECT CASE WHEN COUNT(DISTINCT NULLIF(LTRIM(RTRIM(e.Name)), N'')) > 1 " +
                "                THEN N'Nama tidak unik' " +
                "                ELSE MAX(NULLIF(LTRIM(RTRIM(e.Name)), N'')) END AS Name " +
                "    FROM dbo.M_HRD_Employee e WHERE e.EmployeeID = n.UpdateUser " +
                ") updateEmp " +
                (exportAll ? "ORDER BY n.StartDateTime, n.ActivityId;" : "ORDER BY n.RowNum;");

            DataTable rows;

            using (WAL.BR.CF br = new WAL.BR.CF())
            {
                rows = br.EQuery(sql);
            }

            if (rows == null || (!exportAll && rows.Rows.Count == 0))
                throw new InvalidOperationException("Tidak dapat memuat ringkasan aktivitas.");

            // Export does not need SQL pagination/count metadata. Count the returned rows once.
            if (exportAll)
            {
                total = rows.Rows.Count;
                maxPage = Math.Max(1, (int)(((long)total + pageSize - 1) / pageSize));
                actualPage = Math.Min(requestedPage, maxPage);
            }
            else
            {
                total = Convert.ToInt32(rows.Rows[0]["TotalRows"], CultureInfo.InvariantCulture);
                actualPage = Convert.ToInt32(rows.Rows[0]["PageNo"], CultureInfo.InvariantCulture);
                maxPage = Convert.ToInt32(rows.Rows[0]["MaxPage"], CultureInfo.InvariantCulture);
            }


            return CreateDailyLogSummary(rows.AsEnumerable().Where(r =>
                exportAll || r["RowNum"] != DBNull.Value), date);
        }

        // Single source of the 12-column Excel data shape, for manual and scheduled exports.
        // Routing metadata (LogType, HRD match count) never enters the worksheet.
        private static DataTable CreateDailyLogSummary(IEnumerable<DataRow> rows, DateTime date)
        {
            DataTable summary = new DataTable("SummaryActivities");

            summary.Columns.Add("ReportText", typeof(string));
            summary.Columns.Add("StartText", typeof(string));
            summary.Columns.Add("EndText", typeof(string));
            summary.Columns.Add("FullName", typeof(string));
            summary.Columns.Add("ProfitCenterNo", typeof(string));
            summary.Columns.Add("SectionID", typeof(string));
            summary.Columns.Add("Activity", typeof(string));
            summary.Columns.Add("StatusText", typeof(string));
            summary.Columns.Add("EntryUserName", typeof(string));
            summary.Columns.Add("EntryDate", typeof(DateTime));
            summary.Columns.Add("UpdateUserName", typeof(string));
            summary.Columns.Add("UpdateDate", typeof(DateTime));

            string reportText = date.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture);
            foreach (DataRow r in rows)
            {
                summary.Rows.Add(reportText,
                                    Convert.ToDateTime(r["StartDateTime"]).ToString("HH:mm", CultureInfo.InvariantCulture),
                                    Convert.ToDateTime(r["EndDateTime"]).ToString("HH:mm", CultureInfo.InvariantCulture),
                                    Convert.ToString(r["FullName"]),
                                    Convert.ToString(r["ProfitCenterNo"]),
                                    Convert.ToString(r["SectionID"]),
                                    Convert.ToString(r["Activity"]),
                                    Convert.ToString(r["Status"]),
                                    Convert.ToString(r["EntryUserName"]),
                                    r["EntryDate"],
                                    Convert.ToString(r["UpdateUserName"]),
                                    r["UpdateDate"]
                                );
            }

            return summary;
        }

        private void BindDashboard()
        {
            NormalizeLogType(ddlLogType.SelectedValue);
            if (String.IsNullOrEmpty(SelectedIso)) SelectedIso = TodayIso;
            if (ParseIso(SelectedIso).Date > TodayDate.AddDays(1))
                throw new InvalidOperationException("Tanggal aktivitas maksimal besok.");

            int size = Convert.ToInt32(ddlPageSize.SelectedValue, CultureInfo.InvariantCulture);
            if (size != 10 && size != 20 && size != 50) size = 10;
            int total, completed, filtered;
            int selectedPage = CurrentPage;
            DataTable members = GetMembersPage(SelectedIso, txtSearch.Text, ddlStatus.SelectedValue, size, ref selectedPage, out total, out completed, out filtered);
            CurrentPage = selectedPage;

            DateTime chosen = ParseIso(SelectedIso);
            // txtPeriod adalah satu-satunya sumber tampilan tanggal; dipulihkan saat semua partial postback.
            txtPeriod.Text = FormatDate(SelectedIso);
            txtPeriod.Attributes["data-server-date"] = txtPeriod.Text;
            // Dibaca bootstrap-datepicker tanpa mengekspose properti private C# ke template ASPX.
            txtPeriod.Attributes["data-end-date"] = FormatDate(TomorrowIso);
            lblDateCaption.Text = chosen.ToString("dddd, dd MMMM yyyy", new CultureInfo("id-ID")) +
                                    (SelectedIso == TodayIso ? " . Hari Ini" : SelectedIso == TomorrowIso ? " . Besok" : " . Riwayat");
            btnNext.Enabled = SelectedIso.CompareTo(TomorrowIso) < 0;

            // Total, Sudah, dan Belum diisi berasal dari SQL Server per PeriodDate.
            // Nilai memakai semua anak buah untuk tanggal terpilih (bukan hanya halaman/filter).
            lblTotalMembers.Text = total.ToString("N0", CultureInfo.GetCultureInfo("id-ID"));
            lblCompletedMembers.Text = completed.ToString("N0", CultureInfo.GetCultureInfo("id-ID"));
            lblPendingMembers.Text = (total - completed).ToString("N0", CultureInfo.GetCultureInfo("id-ID"));
            int first = filtered == 0 ? 0 : (CurrentPage - 1) * size + 1;
            int last = Math.Min(filtered, CurrentPage * size);
            lblRange.Text = String.Format(CultureInfo.InvariantCulture, "Menampilkan {0}-{1} dari {2} anggota", first, last, filtered);

            BindSummary();
            memberInputDate = members.Rows.Count > 0 && CanEditEntry(SelectedIso);
            rptMembers.DataSource = members;
            rptMembers.DataBind();

            int maxPage = Math.Max(1, (int)Math.Ceiling(filtered / (double)size));
            btnPagePrevious.Enabled = CurrentPage > 1;
            btnPageNext.Enabled = CurrentPage < maxPage;
            DataTable pages = new DataTable("Halaman");
            pages.Columns.Add("Number", typeof(int));
            pages.Columns.Add("Current", typeof(bool));
            SortedSet<int> pageLinks = new SortedSet<int>();
            pageLinks.Add(1);
            pageLinks.Add(maxPage);
            for (int p = Math.Max(1, CurrentPage - 2); p <= Math.Min(maxPage, CurrentPage + 2); p++)
                pageLinks.Add(p);
            foreach (int p in pageLinks)
                pages.Rows.Add(p, p == CurrentPage);
            rptPages.DataSource = pages;
            rptPages.DataBind();
            ViewState["DashboardContext"] = GetDashboardContext();
        }

        private DataTable GetMembersPage(string selectedDate, string search, string status, int pageSize,
            ref int pageNumber, out int totalMembers, out int completedMembers, out int filteredCount)
        {
            DateTime date = ParseIso(selectedDate).Date;
            if (date > TodayDate.AddDays(1))
                throw new InvalidOperationException("Tanggal aktivitas maksimal besok.");
            if (pageSize != 10 && pageSize != 20 && pageSize != 50) pageSize = 10;
            string periodSql = date.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
            string typeSql = SafeSqlLiteral(SelectedLogType, 10, "Jenis log");
            search = (search ?? "").Trim();
            if (search.Length > 100) search = search.Substring(0, 100);
            string searchSql = search.Length == 0 ? "" : SafeSqlLiteral(search, 100, "Pencarian anggota");
            string sizeSql = pageSize.ToString(CultureInfo.InvariantCulture);
            string requestedPageSql = Math.Max(1, pageNumber).ToString(CultureInfo.InvariantCulture);
            // Status tidak diteruskan sebagai literal SQL.
            string statusPredicate = status == "done" ? " AND ActivityCount > 0 " :
                status == "empty" ? " AND ActivityCount = 0 " : "";

            // Hitung kartu untuk semua anggota yang berhak dilihat; filter hanya memengaruhi daftar.
            // CHARINDEX menggunakan collation CI_AS agar pencarian literal tidak peka huruf besar/kecil.
            string sql = "WITH Members AS ( " +
                                "SELECT member.EmployeeID AS MemberId, member.EmployeeID AS StaffCode, " +
                                "       member.Name AS FullName, member.SectionID AS SectionID, " +
                                "       member.CompanyID as CompanyID, member.LocationID as LocationID, " +
                                "       ISNULL(f.ActivityCount, 0) AS ActivityCount, " +
                                "       ISNULL(CONVERT(varchar(5), f.StartDateTime, 108), '') AS FirstStart, " +
                                "       ISNULL(CONVERT(varchar(5), f.EndDateTime, 108), '') AS FirstEnd, " +
                                "       CAST(CASE WHEN f.StartDateTime IS NOT NULL " +
                                "                 AND CONVERT(date, f.StartDateTime) <> CONVERT(date, f.EndDateTime) " +
                                "                 THEN 1 ELSE 0 END AS bit) AS CrossDay, " +
                                "       CASE WHEN member.EmployeeID = loginEmp.EmployeeID THEN 0 ELSE 1 END AS OwnFirst " +
                                "FROM dbo.m_hrd_employee AS loginEmp " +
                                "INNER JOIN dbo.m_hrd_employee AS member " +
                                "    ON (member.EmployeeID = loginEmp.EmployeeID OR ( " +
                                "         member.CompanyID = loginEmp.CompanyID " +
                // "         AND member.LocationID = loginEmp.LocationID " +
                                "         AND member.ProfitCenterNo = loginEmp.ProfitCenterNo)) " +
                // Ambil SectionList dari inspec_user jika terdaftar dan aktif
                                "OUTER APPLY ( " +
                                "    SELECT TOP (1) u.UserID, u.SectionList " +
                                "    FROM dbo.inspec_user u " +
                                "    WHERE u.UserID = loginEmp.EmployeeID " +
                                "      AND u.IsActive = 1 " +
                                ") iu " +
                // Satu ekspresi APPLY: jumlah aktivitas dan shift pertama.
                                "OUTER APPLY ( " +
                                "    SELECT TOP (1) COUNT(*) OVER () AS ActivityCount, d.StartDateTime, d.EndDateTime " +
                                "    FROM dbo.Inspec_T_DailyLog_Hd h " +
                                "    INNER JOIN dbo.Inspec_T_DailyLog_Dt d " +
                                "        ON d.Idhd = h.Id " +
                                "       AND d.EmployeeID = member.EmployeeID " +
                                "       AND d.IsActive = 1 " +
                                "       AND d.LogType = '" + typeSql + "' " +
                                "    WHERE h.PeriodDate = CONVERT(date, '" + periodSql + "', 112) " +
                                "      AND h.CompanyID = member.CompanyID AND h.LocationID = member.LocationID " +
                                "    ORDER BY d.StartDateTime, d.Id " +
                                ") f " +
                                "WHERE loginEmp.EmployeeID = '" + SafeSqlLiteral(loginScope[0], 10, "Login") + "' " +
                                MemberAccessSql(SelectedSectionSql) +
                "), Matched AS ( " +
                " SELECT *, CASE WHEN (N'" + searchSql + "' = N'' OR " +
                " CHARINDEX(N'" + searchSql + "', ISNULL(CONVERT(nvarchar(max), FullName), N'') COLLATE Latin1_General_100_CI_AS) > 0 OR " +
                " CHARINDEX(N'" + searchSql + "', ISNULL(CONVERT(nvarchar(max), StaffCode), N'') COLLATE Latin1_General_100_CI_AS) > 0) " +
                statusPredicate + " THEN 1 ELSE 0 END AS IsMatch FROM Members " +
                "), Numbered AS ( " +
                " SELECT *, COUNT(*) OVER () AS TotalMembers, " +
                " SUM(CASE WHEN ActivityCount > 0 THEN 1 ELSE 0 END) OVER () AS CompletedMembers, " +
                " SUM(IsMatch) OVER () AS FilteredCount, " +
                " ROW_NUMBER() OVER (PARTITION BY IsMatch ORDER BY OwnFirst, FullName, MemberId) AS RowNum " +
                " FROM Matched " +
                "), PageBounds AS ( " +
                " SELECT *, CASE WHEN FilteredCount = 0 THEN 1 ELSE (CONVERT(bigint, FilteredCount) + " + sizeSql + " - 1) / " + sizeSql + " END AS MaxPage " +
                " FROM Numbered " +
                "), PageInfo AS ( " +
                " SELECT *, CASE WHEN " + requestedPageSql + " > MaxPage THEN MaxPage ELSE " + requestedPageSql + " END AS PageNo " +
                " FROM PageBounds " +
                ") SELECT MemberId, StaffCode, FullName, SectionID, CompanyID, LocationID, ActivityCount, FirstStart, FirstEnd, CrossDay, " +
                " TotalMembers, CompletedMembers, FilteredCount, PageNo, IsMatch " +
                " FROM PageInfo WHERE (IsMatch = 1 AND RowNum BETWEEN ((PageNo - 1) * " + sizeSql + " + 1) AND (PageNo * " + sizeSql + ")) " +
                // Baris metadata saat filter tidak menemukan anggota; tidak ditampilkan pada repeater.
                " OR (FilteredCount = 0 AND IsMatch = 0 AND RowNum = 1) ORDER BY RowNum;";

            DataTable rows;
            using (WAL.BR.CF br = new WAL.BR.CF())
            {
                rows = br.EQuery(sql);
            }
            if (rows == null)
                throw new InvalidOperationException("Query anggota tidak mengembalikan DataTable.");

            totalMembers = 0;
            completedMembers = 0;
            filteredCount = 0;
            pageNumber = 1;
            if (rows.Rows.Count == 0) return rows;

            DataRow metadata = rows.Rows[0];
            totalMembers = Convert.ToInt32(metadata["TotalMembers"], CultureInfo.InvariantCulture);
            completedMembers = Convert.ToInt32(metadata["CompletedMembers"], CultureInfo.InvariantCulture);
            filteredCount = Convert.ToInt32(metadata["FilteredCount"], CultureInfo.InvariantCulture);
            pageNumber = Convert.ToInt32(metadata["PageNo"], CultureInfo.InvariantCulture);
            if (filteredCount == 0) rows.Clear();
            return rows;
        }

        private bool memberInputDate;

        protected void rptMembers_ItemDataBound(object sender, RepeaterItemEventArgs e)
        {
            if (e.Item.ItemType != ListItemType.Item && e.Item.ItemType != ListItemType.AlternatingItem) return;
            DataRowView row = (DataRowView)e.Item.DataItem;
            string memberId = Convert.ToString(row["MemberId"]);
            int count = (int)row["ActivityCount"];
            ((Literal)e.Item.FindControl("litNumber")).Text =
                ((CurrentPage - 1) * Int32.Parse(ddlPageSize.SelectedValue, CultureInfo.InvariantCulture) + e.Item.ItemIndex + 1)
                .ToString(CultureInfo.InvariantCulture);
            Literal shift = (Literal)e.Item.FindControl("litShift");
            Literal status = (Literal)e.Item.FindControl("litStatus");
            if (count == 0)
            {
                shift.Text = "<span class=\"la-secondary\">Belum ada shift</span>";
                status.Text = "<span class=\"la-status\">Belum Diisi</span>";
            }
            else
            {
                shift.Text = "<span class=\"la-shift\">" +
                    HttpUtility.HtmlEncode(Convert.ToString(row["FirstStart"]) + " - " + row["FirstEnd"]) + "</span>" +
                    "<div class=\"la-secondary\">" + ((bool)row["CrossDay"] ? "+1 hari" : FormatDate(SelectedIso)) +
                    (count > 1 ? " . " + count.ToString(CultureInfo.InvariantCulture) + " catatan" : "") + "</div>";
                status.Text = "<span class=\"la-status la-filled\">Sudah Diisi</span>";
            }
            LinkButton toggle = (LinkButton)e.Item.FindControl("btnMember");
            bool opened = String.Equals(ExpandedMemberId, memberId, StringComparison.OrdinalIgnoreCase);
            bool inputDate = memberInputDate;
            toggle.Text = opened ? "Tutup" : count == 0 && inputDate ? "Isi" : "Lihat";
            toggle.CssClass = "la-row-button" + (opened ? " la-close" : count == 0 && inputDate ? " la-fill" : "");
            HtmlTableRow parent = (HtmlTableRow)e.Item.FindControl("trMember");
            HtmlTableRow detail = (HtmlTableRow)e.Item.FindControl("trDetail");
            detail.Visible = opened;
            if (!opened) return;
            parent.Attributes["class"] = "la-member-row la-active-parent";

            DataTable entries = GetActivitiesTable(SelectedIso, memberId);
            Panel view = (Panel)e.Item.FindControl("pnlView");
            Panel editor = (Panel)e.Item.FindControl("pnlEditor");
            Panel confirm = (Panel)e.Item.FindControl("pnlConfirm");
            view.Visible = DetailMode == "view";
            editor.Visible = DetailMode == "add" || DetailMode == "edit";
            confirm.Visible = DetailMode == "delete";
            ((LinkButton)e.Item.FindControl("btnAdd")).Visible = DetailMode == "view" && inputDate;
            if (view.Visible)
            {
                ((Label)e.Item.FindControl("lblEmpty")).Visible = entries.Rows.Count == 0;
                Repeater nested = (Repeater)e.Item.FindControl("rptEntries");
                nested.DataSource = entries.DefaultView;
                nested.DataBind();
            }
            if (editor.Visible) PopulateEditor(e.Item, entries);
            if (confirm.Visible)
            {
                DataRow item = FindDetailRow(entries, SelectedEntryId);
                if (item == null) throw new InvalidOperationException("Catatan tidak ditemukan. Buka ulang detail.");
                ((Literal)e.Item.FindControl("litDeleteStaff")).Text =
                    Convert.ToString(row["FullName"]) + " (" + row["StaffCode"] + ")";
                ((Literal)e.Item.FindControl("litDeleteWhen")).Text =
                    FormatDate(Convert.ToString(item["StartDate"])) + " " + item["StartTime"] + " - " +
                    FormatDate(Convert.ToString(item["EndDate"])) + " " + item["EndTime"] +
                    (Convert.ToString(item["StartDate"]) == Convert.ToString(item["EndDate"]) ? "" : " (+1 hari)");
                ((Literal)e.Item.FindControl("litDeletePreview")).Text = Convert.ToString(item["ActivityText"]);
                string deleteStatus = Convert.ToString(item["StatusText"]);
                ((Literal)e.Item.FindControl("litDeleteStatus")).Text = deleteStatus;
                ((Panel)e.Item.FindControl("pnlDeleteStatus")).Visible = !String.IsNullOrWhiteSpace(deleteStatus);
            }
        }

        private void PopulateEditor(RepeaterItem item, DataTable entries)
        {
            bool editing = DetailMode == "edit";
            if (!draftInitialized)
            {
                if (editing)
                {
                    // Setelah postback lain, sumber data Edit tetap SQL, bukan ViewState.
                    DataRow row = FindDetailRow(entries, SelectedEntryId);
                    if (row == null)
                        throw new InvalidOperationException("Aktivitas sudah berubah. Buka ulang detail.");
                    LoadDraftFromRow(row);
                }
                else
                {
                    InitializeNewDraft();
                }
            }
            ((Label)item.FindControl("lblFormTitle")).Text = editing ? "Edit Aktivitas" : "Isi Aktivitas Baru";
            ((LinkButton)item.FindControl("btnSave")).Text = editing ? "Simpan Perubahan" : "Simpan Aktivitas";
            ((TextBox)item.FindControl("txtStartTime")).Text = DraftStartTime;
            ((TextBox)item.FindControl("txtEndTime")).Text = DraftEndTime;
            ((TextBox)item.FindControl("txtActivity")).Text = DraftActivity;
            ((TextBox)item.FindControl("txtWorkStatus")).Text = DraftStatus;
        }

        private void LoadDraftFromRow(DataRow row)
        {
            DraftStartDate = Convert.ToString(row["StartDate"]);
            DraftEndDate = Convert.ToString(row["EndDate"]);
            DraftStartTime = Convert.ToString(row["StartTime"]);
            DraftEndTime = Convert.ToString(row["EndTime"]);
            DraftActivity = Convert.ToString(row["ActivityText"]);
            DraftStatus = Convert.ToString(row["StatusText"]);
            draftInitialized = true;
        }

        private static DataRow FindDetailRow(DataTable table, int activityId)
        {
            foreach (DataRow row in table.Rows) if ((int)row["ActivityId"] == activityId) return row;
            return null;
        }


        // Cache hanya dalam instance Page (satu request). Tidak dibagikan antar user.
        private readonly Dictionary<string, DataTable> detailRequestCache =
            new Dictionary<string, DataTable>(StringComparer.Ordinal);

        private DataTable GetActivitiesTable(string dateText, string memberId)
        {
            DateTime date = ParseIso(dateText).Date;

            if (date > TodayDate.AddDays(1))
                throw new InvalidOperationException("Tanggal aktivitas maksimal besok.");

            string periodSql = date.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
            string memberSql = SafeSqlLiteral(memberId, 10, "EmployeeID");
            string typeSql = SafeSqlLiteral(SelectedLogType, 10, "Jenis log");
            string sectionSql = SelectedSectionSql;

            string sql =
                "SELECT d.Id AS ActivityId, " +
                "       d.StartDateTime, d.EndDateTime, " +
                "       d.Activity, d.LogType, d.Status, " +
                "       CAST(CASE " +
                "           WHEN h.EmployeeID = loginEmp.EmployeeID " +
                "           THEN 1 ELSE 0 END AS bit) AS IsCurrentMember " +
                "FROM dbo.Inspec_T_DailyLog_Hd h " +
                "INNER JOIN dbo.Inspec_T_DailyLog_Dt d ON d.Idhd = h.Id AND d.IsActive = 1 " +
                "INNER JOIN dbo.m_hrd_employee loginEmp ON loginEmp.EmployeeID = '" + SafeSqlLiteral(loginScope[0], 10, "Login") + "' " +
                "INNER JOIN dbo.m_hrd_employee member ON member.EmployeeID = d.EmployeeID " +
                // Ambil SectionList user login
                "OUTER APPLY ( " +
                "    SELECT TOP (1) u.UserID, u.SectionList " +
                "    FROM dbo.inspec_user u " +
                "    WHERE u.UserID = loginEmp.EmployeeID " +
                "      AND u.IsActive = 1 " +
                ") iu " +
                " WHERE d.EmployeeID = '" + memberSql + "' " +
                "  AND d.LogType = '" + typeSql + "' " +
                "  AND h.PeriodDate = CONVERT(date, '" + periodSql + "', 112) " +
                MemberAccessSql(sectionSql) +
                " AND h.CompanyID = member.CompanyID AND h.LocationID = member.LocationID " +
                "ORDER BY d.StartDateTime, d.Id;";

            DataTable cached;
            if (detailRequestCache.TryGetValue(sql, out cached)) return cached;

            DataTable raw;

            using (WAL.BR.CF br = new WAL.BR.CF())
            {
                raw = br.EQuery(sql);
            }

            if (raw == null)
                throw new InvalidOperationException("Query aktivitas tidak mengembalikan DataTable.");

            DataTable details = NewActivityTable();

            foreach (DataRow row in raw.Rows)
            {
                DateTime started = Convert.ToDateTime(row["StartDateTime"]);
                DateTime finished = Convert.ToDateTime(row["EndDateTime"]);

                details.Rows.Add(
                    Convert.ToInt32(row["ActivityId"], CultureInfo.InvariantCulture),
                    AsIso(started),
                    AsIso(finished),
                    started.ToString("HH:mm", CultureInfo.InvariantCulture),
                    finished.ToString("HH:mm", CultureInfo.InvariantCulture),
                    Convert.ToString(row["Activity"]),
                    Convert.ToString(row["Status"]),
                    Convert.ToString(row["LogType"]),
                    LogTypeLabel(Convert.ToString(row["LogType"])),
                    started,
                    Convert.ToBoolean(row["IsCurrentMember"], CultureInfo.InvariantCulture),
                    started,
                    finished
                );
            }

            detailRequestCache[sql] = details;
            return details;
        }


        private static DataTable NewActivityTable()
        {
            DataTable table = new DataTable("DetailAktivitas");
            table.Columns.Add("ActivityId", typeof(int));
            table.Columns.Add("StartDate", typeof(string));
            table.Columns.Add("EndDate", typeof(string));
            table.Columns.Add("StartTime", typeof(string));
            table.Columns.Add("EndTime", typeof(string));
            table.Columns.Add("ActivityText", typeof(string));
            table.Columns.Add("StatusText", typeof(string));
            table.Columns.Add("LogType", typeof(string));
            table.Columns.Add("LogTypeLabel", typeof(string));
            table.Columns.Add("SortAt", typeof(DateTime));
            DataColumn currentMemberColumn = table.Columns.Add("IsCurrentMember", typeof(bool));
            currentMemberColumn.DefaultValue = false;
            table.Columns.Add("OriginalStartAt", typeof(DateTime));
            table.Columns.Add("OriginalEndAt", typeof(DateTime));
            return table;
        }

        // --------------------------------------------------------------
        // WEB FORMS EVENTS: semua aksi di code-behind (UpdatePanel).
        // --------------------------------------------------------------
        private void ClearOriginalSnapshot()
        {
            // Buang snapshot dari __VIEWSTATE saat tidak sedang Edit/Hapus.
            // SP tetap menerima snapshot asli untuk memeriksa konflik saat diperlukan.
            ViewState.Remove("OriginalStart");
            ViewState.Remove("OriginalEnd");
            ViewState.Remove("OriginalActivity");
            ViewState.Remove("OriginalStatus");
            ViewState.Remove("OriginalLogType");
        }
        private void ResetDetail()
        {
            draftInitialized = false;
            ExpandedMemberId = "";
            DetailMode = "view";
            SelectedEntryId = 0;
            ClearOriginalSnapshot();
        }
        private void SelectDay(string newDate)
        {
            DateTime date;
            if (!DateTime.TryParseExact(newDate, IsoFormat, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out date) || date.Date > TodayDate.AddDays(1))
                throw new InvalidOperationException("Tanggal aktivitas maksimal besok.");
            SelectedIso = AsIso(date);
            CurrentPage = 1;
            SummaryPage = 1;
            SummarySearch = "";
            ResetDetail();
        }
        protected void btnPeriodChanged_Click(object sender, EventArgs e)
        {
            RunAndBind(delegate
            {
                DateTime parsed;
                string raw = (txtPeriod.Text ?? "").Trim();
                // Bootstrap Datepicker memakai dd-MM-yyyy. Parse ketat agar 12-03 tidak ambigu.
                if (!DateTime.TryParseExact(raw, "dd-MM-yyyy", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out parsed))
                {
                    SelectedIso = TodayIso; // pulihkan tanggal valid sebelum SafeBind
                    throw new InvalidOperationException("Tanggal aktivitas tidak valid. Gunakan dd-MM-yyyy.");
                }
                SelectDay(AsIso(parsed)); // reset detail & halaman, lalu BindDashboard memuat ulang Repeater.
            });
        }
        protected void btnToday_Click(object sender, EventArgs e)
        {
            RunAndBind(delegate { SelectDay(TodayIso); });
        }
        protected void btnPrevious_Click(object sender, EventArgs e)
        {
            RunAndBind(delegate { SelectDay(AsIso(ParseIso(SelectedIso).AddDays(-1))); });
        }
        protected void btnNext_Click(object sender, EventArgs e)
        {
            RunAndBind(delegate { SelectDay(AsIso(ParseIso(SelectedIso).AddDays(1))); });
        }
        protected void btnSearch_Click(object sender, EventArgs e)
        {
            RunAndBind(delegate { CurrentPage = 1; ResetDetail(); });
        }
        protected void ddlStatus_SelectedIndexChanged(object sender, EventArgs e)
        {
            RunAndBind(delegate { CurrentPage = 1; ResetDetail(); });
        }
        protected void ddlPageSize_SelectedIndexChanged(object sender, EventArgs e)
        {
            RunAndBind(delegate { CurrentPage = 1; ResetDetail(); });
        }
        protected void btnPagePrevious_Click(object sender, EventArgs e)
        {
            RunAndBind(delegate { CurrentPage = Math.Max(1, CurrentPage - 1); ResetDetail(); });
        }
        protected void btnPageNext_Click(object sender, EventArgs e)
        {
            RunAndBind(delegate { CurrentPage++; ResetDetail(); });
        }
        protected void rptPages_ItemCommand(object source, RepeaterCommandEventArgs e)
        {
            if (e.CommandName != "GoPage") return;
            RunAndBind(delegate
            {
                CurrentPage = Convert.ToInt32(e.CommandArgument, CultureInfo.InvariantCulture);
                ResetDetail();
            });
        }
        protected void rptMembers_ItemCommand(object source, RepeaterCommandEventArgs e)
        {
            if (e.CommandName != "ToggleMember") return;
            RunAndBind(delegate
            {
                string memberId = Convert.ToString(e.CommandArgument);
                if (String.Equals(ExpandedMemberId, memberId, StringComparison.OrdinalIgnoreCase))
                {
                    ResetDetail();
                    return;
                }
                DataTable details = GetActivitiesTable(SelectedIso, memberId);
                ExpandedMemberId = memberId;
                DetailMode = details.Rows.Count == 0 && CanEditEntry(SelectedIso) ? "add" : "view";
                if (DetailMode == "add") InitializeNewDraft();
            });
        }
        private void InitializeNewDraft()
        {
            DateTime nowWib = DateTime.UtcNow.AddHours(7);

            DraftStartDate = SelectedIso;
            DraftStartTime = SelectedIso == TodayIso ? nowWib.ToString("HH:mm", CultureInfo.InvariantCulture) : "08:00";

            DateTime start = ParseIso(DraftStartDate).Add(TimeSpan.ParseExact(DraftStartTime, @"hh\:mm", CultureInfo.InvariantCulture));
            DateTime end = start.AddHours(1);

            DraftEndDate = AsIso(end);
            DraftEndTime = end.ToString("HH:mm", CultureInfo.InvariantCulture);

            // Jangan mengisi jam fiktif untuk form yang dibuka khusus shift malam.
            if (IsNightShiftWindow(start, nowWib) &&
                !IsAllowedActivityDate(start, nowWib.Date, GetAllowedFrom(nowWib.Date)))
            {
                DraftStartTime = "";
                DraftEndTime = "";
                DraftEndDate = AsIso(nowWib.Date);
            }

            DraftActivity = "";
            DraftStatus = "";
            draftInitialized = true;
            SelectedEntryId = 0;
            ClearOriginalSnapshot();
        }
        protected void btnAdd_Click(object sender, EventArgs e)
        {
            RunAndBind(delegate
            {
                if (!CanEditEntry(SelectedIso))
                    throw new InvalidOperationException(
                        "Tanggal ini tidak dapat diisi menurut konfigurasi backfill atau toleransi shift malam.");
                InitializeNewDraft();
                DetailMode = "add";
            });
        }
        protected void btnClose_Click(object sender, EventArgs e)
        {
            RunAndBind(delegate { ResetDetail(); });
        }
        protected void rptEntries_ItemCommand(object source, RepeaterCommandEventArgs e)
        {
            if (e.CommandName != "EditEntry" && e.CommandName != "DeleteEntry") return;
            RunAndBind(delegate
            {
                int entryId = Convert.ToInt32(e.CommandArgument, CultureInfo.InvariantCulture);
                DataRow row = FindDetailRow(GetActivitiesTable(SelectedIso, ExpandedMemberId), entryId);
                if (row == null || !CanEditDetailEntry(row["StartDate"], row["EndDate"], row["IsCurrentMember"]))
                    throw new InvalidOperationException("Catatan ini tidak dapat diubah.");
                SelectedEntryId = entryId;
                OriginalStart = (DateTime)row["OriginalStartAt"];
                OriginalEnd = (DateTime)row["OriginalEndAt"];
                OriginalActivity = Convert.ToString(row["ActivityText"]);
                OriginalStatus = Convert.ToString(row["StatusText"]);
                OriginalLogType = NormalizeLogType(Convert.ToString(row["LogType"]));
                if (e.CommandName == "DeleteEntry")
                {
                    DetailMode = "delete";
                    return;
                }
                DetailMode = "edit";
                LoadDraftFromRow(row);
            });
        }

        // Tetap menerima 830 / 0800 / 8:00 ketika JS input-mask tidak berjalan.
        private static string NormalizeClock(string raw)
        {
            string input = (raw ?? "").Trim();
            int hour, minute;
            if (input.IndexOf(':') >= 0)
            {
                string[] parts = input.Split(':');
                if (parts.Length != 2 ||
                    !Int32.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out hour) ||
                    !Int32.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out minute))
                    throw new InvalidOperationException("Jam tidak valid. Gunakan HH:mm, contohnya 08:30.");
            }
            else
            {
                if (input.Length < 1 || input.Length > 4)
                    throw new InvalidOperationException("Jam tidak valid. Ketik 0800 atau 08:00.");
                if (input.Length <= 2)
                {
                    if (!Int32.TryParse(input, NumberStyles.None, CultureInfo.InvariantCulture, out hour))
                        throw new InvalidOperationException("Jam harus berupa angka.");
                    minute = 0;
                }
                else
                {
                    if (!Int32.TryParse(input.Substring(0, input.Length - 2), NumberStyles.None, CultureInfo.InvariantCulture, out hour) ||
                        !Int32.TryParse(input.Substring(input.Length - 2), NumberStyles.None, CultureInfo.InvariantCulture, out minute))
                        throw new InvalidOperationException("Jam harus berupa angka.");
                }
            }
            if (hour < 0 || hour > 23 || minute < 0 || minute > 59)
                throw new InvalidOperationException("Jam tidak valid. Jam 00-23, menit 00-59.");
            return hour.ToString("00", CultureInfo.InvariantCulture) + ":" +
                minute.ToString("00", CultureInfo.InvariantCulture);
        }

        private static RepeaterItem FindParentItem(Control child)
        {
            Control cursor = child;
            while (cursor != null && !(cursor is RepeaterItem)) cursor = cursor.Parent;
            return cursor as RepeaterItem;
        }
        protected void btnSave_Click(object sender, EventArgs e)
        {
            RepeaterItem repeaterRow = FindParentItem((Control)sender);
            RunAndBind(delegate
            {
                if (repeaterRow == null || String.IsNullOrEmpty(ExpandedMemberId) ||
                    (DetailMode != "add" && DetailMode != "edit"))
                    throw new InvalidOperationException("Form tidak tersedia. Buka ulang detail.");
                bool editing = DetailMode == "edit";
                // Baca input POST langsung dari TextBox, lalu simpan dalam field request-local
                // agar jika validasi gagal, form dan toast tetap menampilkan nilai pengguna.
                HiddenField hfSection = repeaterRow.FindControl("hfMemberSectionID") as HiddenField;
                if (hfSection == null)
                    throw new InvalidOperationException("SectionID tidak ditemukan.");

                string sectionId = (hfSection.Value ?? "").Trim();
                DraftStartTime = ((TextBox)repeaterRow.FindControl("txtStartTime")).Text;
                DraftEndTime = ((TextBox)repeaterRow.FindControl("txtEndTime")).Text;
                DraftActivity = ((TextBox)repeaterRow.FindControl("txtActivity")).Text;
                DraftStatus = ((TextBox)repeaterRow.FindControl("txtWorkStatus")).Text;
                draftInitialized = true;
                DraftStartTime = NormalizeClock(DraftStartTime);
                DraftEndTime = NormalizeClock(DraftEndTime);
                // Jam input sudah otomatis dirapikan oleh JS; server tetap memvalidasi.
                TimeSpan startClock, endClock;
                if (!TimeSpan.TryParseExact(DraftStartTime, @"hh\:mm", CultureInfo.InvariantCulture, out startClock) ||
                    !TimeSpan.TryParseExact(DraftEndTime, @"hh\:mm", CultureInfo.InvariantCulture, out endClock))
                    throw new InvalidOperationException("Jam harus HH:mm, contohnya 08:00 atau ketik 0800.");
                DraftStartDate = SelectedIso;
                DraftEndDate = AsIso(ParseIso(DraftStartDate).AddDays(endClock <= startClock ? 1 : 0));
                // Data lama bisa memiliki detik non-zero, termasuk kedua jam dalam menit yang sama.
                if (editing && DraftStartDate == AsIso(OriginalStart) &&
                    DraftStartTime == OriginalStart.ToString("HH:mm", CultureInfo.InvariantCulture) &&
                    DraftEndTime == OriginalEnd.ToString("HH:mm", CultureInfo.InvariantCulture))
                    DraftEndDate = AsIso(OriginalEnd);
                SaveToSql(editing, sectionId);
                SelectedIso = DraftStartDate;
                DetailMode = "view";
                SelectedEntryId = 0;
                ClearOriginalSnapshot();
                ShowNotice(editing ? "Aktivitas diperbarui" : "Aktivitas tersimpan", editing ? "Perubahan aktivitas berhasil disimpan." : "Aktivitas berhasil disimpan.", false);
            });
        }
        protected void btnConfirmDelete_Click(object sender, EventArgs e)
        {
            RunAndBind(delegate
            {
                if (DetailMode != "delete" || SelectedEntryId <= 0 || String.IsNullOrEmpty(ExpandedMemberId))
                    throw new InvalidOperationException("Konfirmasi tidak tersedia.");
                DeleteFromSql();
                DetailMode = "view";
                SelectedEntryId = 0;
                ClearOriginalSnapshot();
                ShowNotice("Aktivitas dihapus", "Aktivitas berhasil dihapus.", false);
            });
        }
        protected void btnCancel_Click(object sender, EventArgs e)
        {
            RunAndBind(delegate
            {
                DetailMode = "view";
                SelectedEntryId = 0;
                ClearOriginalSnapshot();
            });
        }

        private static string SafeSqlLiteral(string input, int maxLength, string fieldName)
        {
            if (String.IsNullOrWhiteSpace(input) || input.Length > maxLength)
                throw new InvalidOperationException(fieldName + " tidak valid.");
            return input.Replace("'", "''");
        }

        private void EnsureWriteContext()
        {
            if (!OrganizationReady || organizationChanged)
                throw new InvalidOperationException("Data tidak tersedia. Buka ulang detail.");
            string[] previous = ViewState["DashboardContext"] as string[];
            string[] previousScope = ViewState["LoginScope"] as string[];
            if (filterAdjusted || previous == null || previous.Length < 3 || previousScope == null ||
                !previousScope.SequenceEqual(loginScope) ||
                !String.Equals(previous[0], SelectedIso, StringComparison.Ordinal) ||
                !String.Equals(previous[1], SelectedLogType, StringComparison.Ordinal) ||
                !String.Equals(previous[2], SelectedSectionCode, StringComparison.Ordinal))
            {
                ResetDetail();
                throw new InvalidOperationException("Tanggal, jenis log, section, konfigurasi atau hak akses berubah. Buka ulang detail.");
            }
        }

        private string ReadMemberSection(out string memberLocation)
        {
            string member = SafeSqlLiteral(ExpandedMemberId, 10, "EmployeeID");
            DataTable rows;
            using (WAL.BR.CF br = new WAL.BR.CF())
                rows = br.EQuery("SELECT SectionID, ProfitCenterNo, LocationID FROM dbo.M_HRD_Employee WHERE EmployeeID='" + member + "' AND TerminationDate=''" +
                    " AND CompanyID='" + SafeSqlLiteral(loginScope[1].Trim(), 10, "CompanyID") + "'");
            // TEMP: AND LocationID = loginScope[2] is not a member access filter.
            if (rows == null || rows.Rows.Count != 1) throw new InvalidOperationException("Organisasi karyawan tidak ditemukan atau tidak unik.");
            if (!String.Equals(Convert.ToString(rows.Rows[0]["ProfitCenterNo"]).Trim(), loginScope[3].Trim(), StringComparison.Ordinal))
                throw new InvalidOperationException("Profit Center karyawan berubah atau tidak diizinkan.");
            memberLocation = Convert.ToString(rows.Rows[0]["LocationID"]).Trim();
            SafeSqlLiteral(memberLocation, 3, "LocationID karyawan");
            string section = Convert.ToString(rows.Rows[0]["SectionID"]).Trim();
            if (section == "ALL" || !allowedSectionCodes.Contains(section) || (policySection != "ALL" && section != policySection))
                throw new InvalidOperationException("Section karyawan berubah atau tidak diizinkan. Buka ulang detail.");
            return section;
        }
        private void WithMemberPolicy(string section, Action action)
        {
            DailyLogPolicy p = LoadSectionPolicy(section);
            if (p == null)
                throw new InvalidOperationException("Konfigurasi Daily Log belum tersedia. Silakan hubungi administrator.");
            if (!p.LogTypes.Rows.Cast<DataRow>().Any(r => (string)r["Code"] == SelectedLogType))
                throw new InvalidOperationException("Jenis log tidak diizinkan untuk Section karyawan ini.");
            writePolicy = p; holidayWindowToday = null;
            try { action(); }
            finally { writePolicy = null; holidayWindowToday = null; }
        }
        private void SaveToSql(bool editing, string sectionid)
        {
            EnsureWriteContext();
            string memberLocation;
            string actualSection = ReadMemberSection(out memberLocation);
            if (!String.Equals(actualSection, sectionid, StringComparison.Ordinal))
                throw new InvalidOperationException("Section karyawan berubah. Buka ulang detail.");
            WithMemberPolicy(actualSection, delegate { SaveToSqlCore(editing, actualSection, memberLocation); });
        }
        private void SaveToSqlCore(bool editing, string sectionid, string memberLocation)
        {
            if (String.IsNullOrWhiteSpace(ExpandedMemberId) || ExpandedMemberId.Length > 10)
                throw new InvalidOperationException("EmployeeID tidak valid.");

            DateTime startDate, endDate, startAt, endAt;
            if (!DateTime.TryParseExact(DraftStartDate, IsoFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out startDate) ||
                !DateTime.TryParseExact(DraftEndDate, IsoFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out endDate))
                throw new InvalidOperationException("Tanggal tidak valid.");

            if (endDate.Date < startDate.Date || endDate.Date > startDate.Date.AddDays(1))
            {
                throw new InvalidOperationException(
                    "Tanggal aktivitas tidak diizinkan atau kalender libur belum tersedia.");
            }

            if (!DateTime.TryParseExact(DraftStartDate + " " + DraftStartTime, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out startAt) || !DateTime.TryParseExact(DraftEndDate + " " + DraftEndTime,
                    "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out endAt))
                throw new InvalidOperationException("Jam harus HH:mm, misalnya 08:00.");

            // Jangan menghapus detik historis bila jam yang terlihat tidak diubah.
            if (editing)
            {
                if (startAt.Date == OriginalStart.Date && DraftStartTime == OriginalStart.ToString("HH:mm", CultureInfo.InvariantCulture))
                    startAt = OriginalStart;
                if (endAt.Date == OriginalEnd.Date && DraftEndTime == OriginalEnd.ToString("HH:mm", CultureInfo.InvariantCulture))
                    endAt = OriginalEnd;
            }
            DailyLogPolicy policy = GetDailyLogPolicy();
            if (endAt <= startAt || endAt - startAt > TimeSpan.FromHours(policy.MaxDurationHours))
                throw new InvalidOperationException("Durasi harus lebih dari 0 dan maksimal " + policy.MaxDurationHours + " jam.");

            DateTime nowWib = DateTime.UtcNow.AddHours(7);
            DateTime calendarDate = nowWib.Date;
            DateTime allowedFrom = startDate.Date == calendarDate ? calendarDate : GetAllowedFrom(calendarDate);
            // Periksa ulang jam setelah kemungkinan request API.
            nowWib = DateTime.UtcNow.AddHours(7);
            if (nowWib.Date != calendarDate || !IsAllowedActivity(startAt, endAt, nowWib, allowedFrom) ||
                (editing && !IsAllowedActivity(OriginalStart, OriginalEnd, nowWib, allowedFrom, false)))
                throw new InvalidOperationException(
                    "Tanggal tidak diizinkan menurut konfigurasi backfill atau toleransi shift malam.");

            string typeCode = SelectedLogType;
            string activity = (DraftActivity ?? "").Trim();
            string statusText = (DraftStatus ?? "").Trim();
            if (activity.Length == 0 || activity.Length > 1000)
                throw new InvalidOperationException("Aktivitas wajib diisi, maksimal 1000 karakter.");

            if (policy.IsStatusRequired && statusText.Length == 0)
                throw new InvalidOperationException("Status wajib diisi menurut konfigurasi.");
            if (statusText.Length > 200)
                throw new InvalidOperationException("Status maksimal 200 karakter.");
            if (editing && OriginalLogType != typeCode)
                throw new InvalidOperationException("Jenis log berubah. Buka ulang catatan terlebih dahulu.");

            using (BRC.T_DailyLogEmployee br = new BRC.T_DailyLogEmployee())
            {
                if (editing)
                {
                    if (SelectedEntryId <= 0 || OriginalStart == DateTime.MinValue)
                        throw new InvalidOperationException("Catatan tidak tersedia. Buka ulang detail.");
                    if (startAt.Date != OriginalStart.Date)
                        throw new InvalidOperationException("Tanggal mulai tidak boleh berubah saat Edit.");
                }

                br.InsertUpdateData(editing, ExpandedMemberId, loginScope[0], startAt, endAt, activity, typeCode, SelectedEntryId,
                                    OriginalStart, OriginalEnd, OriginalActivity, OriginalLogType, startDate.Date, statusText, OriginalStatus,
                                    policy.CompanyID, policy.LocationID, policy.ProfitCenterNo, sectionid, allowedFrom, calendarDate, policy.PolicyStamp, true, memberLocation);
                detailRequestCache.Clear();
            }
        }

        private void DeleteFromSql()
        {
            EnsureWriteContext();
            string memberLocation;
            string actualSection = ReadMemberSection(out memberLocation);
            WithMemberPolicy(actualSection, delegate { DeleteFromSqlCore(memberLocation); });
        }
        private void DeleteFromSqlCore(string memberLocation)
        {
            using (BRC.T_DailyLogEmployee br = new BRC.T_DailyLogEmployee())
            {
                if (String.IsNullOrWhiteSpace(ExpandedMemberId) || ExpandedMemberId.Length > 10 || SelectedEntryId <= 0 || OriginalStart == DateTime.MinValue)
                    throw new InvalidOperationException("Aktivitas tidak valid. Buka ulang detail.");
                DateTime calendarDate = TodayDate;
                DateTime allowedFrom = OriginalStart.Date == calendarDate ? calendarDate : GetAllowedFrom(calendarDate);
                DateTime nowWib = DateTime.UtcNow.AddHours(7);
                if (nowWib.Date != calendarDate || !IsAllowedActivity(OriginalStart, OriginalEnd, nowWib, allowedFrom, false))
                    throw new InvalidOperationException("Tanggal ini tidak diperbolehkan untuk dihapus atau kalender libur belum tersedia.");
                DailyLogPolicy policy = GetDailyLogPolicy();
                br.DeleteData(SelectedEntryId, ExpandedMemberId, loginScope[0],
                    policy.CompanyID, policy.LocationID, policy.ProfitCenterNo, OriginalStart, OriginalEnd,
                    OriginalActivity, OriginalStatus, OriginalLogType, allowedFrom, calendarDate, GetDailyLogPolicy().PolicyStamp, true, memberLocation);
                detailRequestCache.Clear();
            }
        }


        // Excel sheet names are limited to 31 characters and are case-insensitively unique.
        private static string GetDailyLogSheetName(string section, HashSet<string> usedNames)
        {
            string name = (section ?? "").Trim();
            char[] invalid = new char[] { ':', '\\', '/', '?', '*', '[', ']' };
            name = new string(name.Select(c => Array.IndexOf(invalid, c) >= 0 || Char.IsControl(c) ? '_' : c).ToArray());
            name = name.Trim().Trim('\'').Trim();
            if (name.Length == 0) name = "Tanpa Section";
            // History is reserved by Excel for its change history sheet.
            if (String.Equals(name, "History", StringComparison.OrdinalIgnoreCase)) name = "History_Section";

            string candidate = name.Length > 31 ? name.Substring(0, 31) : name;
            candidate = candidate.TrimEnd('\'');
            int number = 2;
            while (!usedNames.Add(candidate))
            {
                string suffix = "_" + number.ToString(CultureInfo.InvariantCulture);
                int limit = 31 - suffix.Length;
                candidate = (name.Length > limit ? name.Substring(0, limit) : name) + suffix;
                number++;
            }
            return candidate;
        }

        private static void CreateDailyLogWorksheet(ExcelPackage pck, string sheetName,
            DataTable dt, DateTime reportTime, string companyId, string userId)
        {
            OfficeOpenXml.ExcelWorksheet wsSheet1 = pck.Workbook.Worksheets.Add(sheetName);
            int StartRow_H, StartRow_D, EndRow_H, EndRow_D;
            int RowTmp = 0;

            RowTmp = RowTmp + 1;

            wsSheet1.Cells["A" + RowTmp + ":" + "B" + RowTmp].Merge = true;
            // TEMP: gunakan CompanyID HRD yang tervalidasi untuk judul report.
            // Nama Company MasterPage tidak dipakai karena bisa berbeda dengan HRD.
            // string companyName = (Master.Mn_CompanyName ?? "").Trim();
            // wsSheet1.Cells["A" + RowTmp].Value =
            //     String.Equals((Master.Mn_CompanyID ?? "").Trim(), loginScope[1], StringComparison.Ordinal) && companyName.Length > 0
            //     ? companyName.ToUpper() : loginScope[1];
            wsSheet1.Cells["A" + RowTmp].Value = companyId;

            wsSheet1.Cells["K" + RowTmp + ":" + "L" + RowTmp].Merge = true;
            wsSheet1.Cells["K" + RowTmp].Value = "Date : " + reportTime.ToString(GF.FormatDate);

            RowTmp = RowTmp + 1;
            wsSheet1.Cells["A" + RowTmp + ":" + "B" + RowTmp].Merge = true;
            wsSheet1.Cells["A" + RowTmp].Value = "User ID : " + userId;

            wsSheet1.Cells["K" + RowTmp + ":" + "L" + RowTmp].Merge = true;
            wsSheet1.Cells["K" + RowTmp].Value = "Time : " + reportTime.ToString(GF.FormatTime);

            RowTmp = RowTmp + 1;
            wsSheet1.Cells["A" + RowTmp + ":" + "L" + RowTmp].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
            wsSheet1.Cells["A" + RowTmp + ":" + "L" + RowTmp].Merge = true;
            wsSheet1.Cells["A" + RowTmp].Style.Font.Size = 20;
            wsSheet1.Cells["A" + RowTmp].Style.Font.Bold = true;
            wsSheet1.Cells["A" + RowTmp].Style.Font.UnderLine = true;
            wsSheet1.Cells["A" + RowTmp].Value = "DAILY LOG ACTIVITIES";

            RowTmp = RowTmp + 1;
            StartRow_H = RowTmp;

            wsSheet1.Cells["A" + RowTmp].Value = "Date";
            wsSheet1.Cells["B" + RowTmp].Value = "Start Time";
            wsSheet1.Cells["C" + RowTmp].Value = "End Time";
            wsSheet1.Cells["D" + RowTmp].Value = "Name";
            wsSheet1.Cells["E" + RowTmp].Value = "Profit Center";
            wsSheet1.Cells["F" + RowTmp].Value = "Section";
            wsSheet1.Cells["G" + RowTmp].Value = "Activity";
            wsSheet1.Cells["H" + RowTmp].Value = "Status";
            wsSheet1.Cells["I" + RowTmp].Value = "Entry User";
            wsSheet1.Cells["J" + RowTmp].Value = "Entry Date";
            wsSheet1.Cells["K" + RowTmp].Value = "Update User";
            wsSheet1.Cells["L" + RowTmp].Value = "Update Date";

            EndRow_H = RowTmp;

            RowTmp = RowTmp + 1;
            StartRow_D = RowTmp;
            if (dt.Rows.Count > 0)
            {
                wsSheet1.Cells[RowTmp, 1].LoadFromDataTable(dt, false);
                int lastDataRow = RowTmp + dt.Rows.Count - 1;
                wsSheet1.Cells[RowTmp, 10, lastDataRow, 10].Style.Numberformat.Format = "dd-mm-yyyy hh:mm:ss";
                wsSheet1.Cells[RowTmp, 12, lastDataRow, 12].Style.Numberformat.Format = "dd-mm-yyyy hh:mm:ss";
            }
            EndRow_D = dt.Rows.Count == 0 ? EndRow_H : RowTmp + dt.Rows.Count - 1;

            wsSheet1.Cells[Convert.ToInt32(StartRow_H), 1, Convert.ToInt32(EndRow_D), dt.Columns.Count].Style.Border.BorderAround(ExcelBorderStyle.Medium);
            wsSheet1.Cells[Convert.ToInt32(StartRow_H), 1, Convert.ToInt32(StartRow_H), dt.Columns.Count].Style.Border.BorderAround(ExcelBorderStyle.Medium);

            wsSheet1.Cells.AutoFitColumns();
            wsSheet1.Column(10).Width = Math.Max(22, wsSheet1.Column(10).Width);
            wsSheet1.Column(12).Width = Math.Max(22, wsSheet1.Column(12).Width);

            wsSheet1.View.FreezePanes(StartRow_D, 1);
            wsSheet1.View.ZoomScale = 80;

            wsSheet1.PrinterSettings.Scale = 63;
            wsSheet1.PrinterSettings.TopMargin = 0.15M;
            wsSheet1.PrinterSettings.LeftMargin = 0.15M;
            wsSheet1.PrinterSettings.RightMargin = 0.15M;
            wsSheet1.PrinterSettings.BottomMargin = 0.15M;
        }

        // Server-side entry point for R_Report. Do not call this as a WebMethod.
        // The calling page must enforce menu read permission (Daily Log 11011).
        internal static ReportFileResult GenerateDailyLogXlsx(
            string companyId, string locationId, string profitCenterNo,
            string sectionId, DateTime periodDate, string logType,
            string userId, string summarySearch)
        {
            companyId = (companyId ?? "").Trim();
            locationId = (locationId ?? "").Trim();
            profitCenterNo = (profitCenterNo ?? "").Trim();
            sectionId = (sectionId ?? "").Trim();
            logType = (logType ?? "").Trim();
            userId = (userId ?? "").Trim();

            string currentEmployee = (GFC.TryCurrentEmployeeID() ?? "").Trim();
            if (currentEmployee.Length == 0 ||
                !String.Equals(currentEmployee, userId, StringComparison.Ordinal))
                throw new UnauthorizedAccessException("UserID harus sama dengan EmployeeID login.");

            string loginSql = SafeSqlLiteral(currentEmployee, 10, "Login");
            string companySql = SafeSqlLiteral(companyId, 10, "CompanyID");
            string locationSql = SafeSqlLiteral(locationId, 3, "LocationID HRD");
            SafeSqlLiteral(profitCenterNo, 20, "ProfitCenterNo");
            string sectionSql = SafeSqlLiteral(sectionId, 50, "SectionID");
            SafeSqlLiteral(logType, 10, "LogType");
            if (periodDate.Date > TodayDate.AddDays(1))
                throw new InvalidOperationException("Tanggal aktivitas maksimal besok.");

            DataTable loginRows = ReadDailyLogLoginRows(loginSql);
            if (loginRows.Rows.Count != 1)
                throw new UnauthorizedAccessException("Organisasi HRD login tidak unik atau tidak tersedia.");

            DataRow row = loginRows.Rows[0];
            if (!String.Equals(Convert.ToString(row["CompanyID"]).Trim(), companyId, StringComparison.Ordinal) ||
                !String.Equals(Convert.ToString(row["LocationID"]).Trim(), locationId, StringComparison.Ordinal) ||
                !String.Equals(Convert.ToString(row["ProfitCenterNo"]).Trim(), profitCenterNo, StringComparison.Ordinal))
                throw new UnauthorizedAccessException("Scope Company/Location/Profit Center tidak sesuai HRD login.");

            string ownSection = Convert.ToString(row["SectionID"]).Trim();
            SafeSqlLiteral(ownSection, 50, "Section HRD");
            if (ownSection.Equals("ALL", StringComparison.OrdinalIgnoreCase))
                throw new UnauthorizedAccessException("Section HRD login tidak valid.");

            bool isSupervisor = Convert.ToBoolean(row["IsInspecSpv"], CultureInfo.InvariantCulture);
            var allowed = new HashSet<string>(StringComparer.Ordinal) { ownSection };
            if (isSupervisor && row["InspecUserID"] != DBNull.Value)
            {
                DataTable actual = ReadDailyLogAllowedSectionRows(loginSql, companySql, locationSql);
                foreach (DataRow member in actual.Rows)
                {
                    string code = Convert.ToString(member["SectionID"]).Trim();
                    if (code.Length == 0 || code.Equals("ALL", StringComparison.OrdinalIgnoreCase)) continue;
                    SafeSqlLiteral(code, 50, "SectionID master");
                    allowed.Add(code);
                }
            }

            bool all = String.Equals(sectionId, "ALL", StringComparison.Ordinal);
            if (all ? (!isSupervisor || allowed.Count < 2) : !allowed.Contains(sectionId))
                throw new UnauthorizedAccessException("Section tidak diizinkan untuk login ini.");

            string[] scope = { currentEmployee, companyId, locationId, profitCenterNo, ownSection };
            // Same resolver and log-type intersection as the existing Daily Log page.
            // Every section in ALL must have a valid policy and allow the chosen log type.
            IEnumerable<string> sections = all
                ? allowed.OrderBy(x => x, StringComparer.Ordinal)
                : (IEnumerable<string>)new string[] { sectionId };
            DailyLogPolicy policy = null;
            foreach (string section in sections)
            {
                DailyLogPolicy candidate = ReadDailyLogSectionPolicy(scope, section);
                if (candidate == null)
                    throw new InvalidOperationException("Konfigurasi Daily Log belum tersedia untuk Section " + section + ".");
                if (!candidate.LogTypes.Rows.Cast<DataRow>().Any(r =>
                    String.Equals((string)r["Code"], logType, StringComparison.Ordinal)))
                    throw new UnauthorizedAccessException("Jenis log tidak diizinkan untuk Section " + section + ".");
                if (policy == null) policy = candidate;
            }
            if (policy == null) throw new InvalidOperationException("Konfigurasi Daily Log belum tersedia.");

            int total, page, maxPage;
            DataTable dt = GetSummaryActivityDataCore(true, periodDate, currentEmployee,
                logType, sectionSql, policy, summarySearch, 1, out total, out page, out maxPage);
            return SaveDailyLogWorkbook(dt, companyId, locationId, sectionId, currentEmployee);
        }

        // Trusted internal scheduler only. Scope is the transaction header Company/Location/date.
        // Profit center uses current active HRD; Section and LogType are transaction snapshots.
        // No supervisor identity, default log type, WebForms controls or session is required.
        private static DataTable ReadScheduledDepartmentActivity(string companyId,
            string locationId, DateTime periodDate)
        {
            string companySql = SafeSqlLiteral(companyId, 10, "CompanyID");
            string locationSql = SafeSqlLiteral(locationId, 3, "LocationID");
            string period = periodDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture);

            // Aggregate HRD per employee before joining so duplicate active records cannot
            // duplicate activities or route an employee to an arbitrary department.
            string sql =
                "WITH ScopedActivity AS ( " +
                " SELECT d.Id AS ActivityId, d.EmployeeID, d.StartDateTime, d.EndDateTime, " +
                "        d.SectionID, d.LogType, d.Activity, d.Status, " +
                "        d.EntryUser, d.EntryDate, d.UpdateUser, d.UpdateDate " +
                " FROM dbo.Inspec_T_DailyLog_Hd h " +
                " INNER JOIN dbo.Inspec_T_DailyLog_Dt d ON d.Idhd = h.Id AND d.IsActive = 1 " +
                " WHERE h.CompanyID = '" + companySql + "' " +
                " AND h.LocationID = '" + locationSql + "' " +
                " AND h.PeriodDate = CONVERT(date, '" + period + "', 112) " +
                "), EmployeeIds AS ( " +
                " SELECT DISTINCT EmployeeID FROM ScopedActivity " +
                "), EmployeeOrg AS ( " +
                " SELECT m.EmployeeID, COUNT(1) AS HrdCount, " +
                "        MAX(m.Name) AS FullName, MAX(m.ProfitCenterNo) AS ProfitCenterNo, " +
                "        MAX(m.LocationID) AS CurrentLocationID " +
                " FROM dbo.M_HRD_Employee m " +
                " INNER JOIN EmployeeIds e ON e.EmployeeID = m.EmployeeID " +
                " WHERE m.CompanyID = '" + companySql + "' AND m.TerminationDate = '' " +
                " GROUP BY m.EmployeeID " +
                ") " +
                "SELECT n.ActivityId, n.StartDateTime, n.EndDateTime, " +
                "       ISNULL(m.FullName, n.EmployeeID) AS FullName, " +
                "       m.ProfitCenterNo, n.SectionID, n.LogType, n.Activity, n.Status, " +
                "       ISNULL(m.HrdCount, 0) AS HrdCount, m.CurrentLocationID, " +
                "       CASE WHEN NULLIF(LTRIM(RTRIM(n.EntryUser)), '') IS NULL THEN N'' " +
                "            ELSE ISNULL(entryEmp.Name, N'Nama tidak ditemukan') END AS EntryUserName, " +
                "       n.EntryDate, " +
                "       CASE WHEN NULLIF(LTRIM(RTRIM(n.UpdateUser)), '') IS NULL THEN N'' " +
                "            ELSE ISNULL(updateEmp.Name, N'Nama tidak ditemukan') END AS UpdateUserName, " +
                "       n.UpdateDate " +
                "FROM ScopedActivity n LEFT JOIN EmployeeOrg m ON m.EmployeeID = n.EmployeeID " +
                // Lookup nama pencatat/pengubah tanpa memfilter karyawan historis.
                // Agregat memastikan lookup tidak menggandakan baris aktivitas.
                "OUTER APPLY ( " +
                "    SELECT CASE WHEN COUNT(DISTINCT NULLIF(LTRIM(RTRIM(e.Name)), N'')) > 1 " +
                "                THEN N'Nama tidak unik' " +
                "                ELSE MAX(NULLIF(LTRIM(RTRIM(e.Name)), N'')) END AS Name " +
                "    FROM dbo.M_HRD_Employee e WHERE e.EmployeeID = n.EntryUser " +
                ") entryEmp " +
                "OUTER APPLY ( " +
                "    SELECT CASE WHEN COUNT(DISTINCT NULLIF(LTRIM(RTRIM(e.Name)), N'')) > 1 " +
                "                THEN N'Nama tidak unik' " +
                "                ELSE MAX(NULLIF(LTRIM(RTRIM(e.Name)), N'')) END AS Name " +
                "    FROM dbo.M_HRD_Employee e WHERE e.EmployeeID = n.UpdateUser " +
                ") updateEmp " +
                "ORDER BY n.StartDateTime, n.ActivityId;";

            using (WAL.BR.CF br = new WAL.BR.CF())
            {
                DataTable rows = br.EQuery(sql);
                if (rows == null)
                    throw new InvalidOperationException("Data scheduled Daily Log tidak dapat dimuat.");
                return rows;
            }
        }

        // New scheduler contract: one result per profit center with activity.
        internal static ReportFileResult[] GenerateScheduledDailyLogXlsx(
            string companyId, string locationId, DateTime periodDate, string userId)
        {
            return GenerateScheduledDailyLogXlsx(companyId, locationId, periodDate, userId, "ALL");
        }

        internal static ReportFileResult[] GenerateScheduledDailyLogXlsx(
            string companyId, string locationId, DateTime periodDate, string userId, string requestedProfitCenterNo)
        {
            companyId = (companyId ?? String.Empty).Trim();
            locationId = (locationId ?? String.Empty).Trim();
            periodDate = periodDate.Date;
            SafeSqlLiteral(companyId, 10, "CompanyID");
            SafeSqlLiteral(locationId, 3, "LocationID");
            if (companyId.Any(Char.IsControl) || locationId.Any(Char.IsControl) ||
                String.Equals(companyId, "ALL", StringComparison.OrdinalIgnoreCase) ||
                String.Equals(locationId, "ALL", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("CompanyID dan LocationID harus konkret dan valid.");
            if (periodDate.Year < 1753 || periodDate > TodayDate.AddDays(1))
                throw new ArgumentException("PeriodDate tidak valid.");

            requestedProfitCenterNo = (requestedProfitCenterNo ?? "ALL").Trim();
            if (requestedProfitCenterNo.Length == 0) requestedProfitCenterNo = "ALL";
            SafeSqlLiteral(requestedProfitCenterNo, 20, "ProfitCenterNo filter");
            if (requestedProfitCenterNo.Any(Char.IsControl))
                throw new ArgumentException("ProfitCenterNo filter tidak valid.");

            DataTable rows = ReadScheduledDepartmentActivity(companyId, locationId, periodDate);
            if (!String.Equals(requestedProfitCenterNo, "ALL", StringComparison.OrdinalIgnoreCase))
            {
                DataTable filteredRows = rows.Clone();
                foreach (DataRow sourceRow in rows.Rows)
                {
                    if (String.Equals(Convert.ToString(sourceRow["ProfitCenterNo"]).Trim(),
                        requestedProfitCenterNo, StringComparison.OrdinalIgnoreCase))
                        filteredRows.ImportRow(sourceRow);
                }
                rows = filteredRows;
            }

            // Fail closed BEFORE creating any files if routing cannot be established.
            // Never silently drop ambiguous/missing HRD assignments or send across locations.
            foreach (DataRow row in rows.Rows)
            {
                if (Convert.ToInt32(row["HrdCount"], CultureInfo.InvariantCulture) != 1 ||
                    !String.Equals(Convert.ToString(row["CurrentLocationID"]).Trim(), locationId,
                        StringComparison.OrdinalIgnoreCase) ||
                    String.IsNullOrWhiteSpace(Convert.ToString(row["ProfitCenterNo"])) ||
                    String.Equals(Convert.ToString(row["ProfitCenterNo"]).Trim(), "ALL", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Mapping HRD aktif tidak valid untuk ActivityId " +
                        Convert.ToString(row["ActivityId"], CultureInfo.InvariantCulture) +
                        ". Periksa Company, Location, dan Profit Center sebelum mengirim laporan.");
            }

            var results = new List<ReportFileResult>();
            var departments = rows.AsEnumerable()
                .GroupBy(r => Convert.ToString(r["ProfitCenterNo"]).Trim(), StringComparer.OrdinalIgnoreCase)
                .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase);
            if (rows.Rows.Count == 0) return results.ToArray();
            // Same per-user ViewTmp folder as GenerateInspectionXlsxCore.
            // The caller must authorize the output identity and protect this folder.
            string outputRoot = R_Report.GetReportUserFolder(GF.Path_FolerView(), userId);
            foreach (var department in departments)
            {
                string profitCenterNo = department.Key;
                try
                {
                    // Validate the entire department before writing; do not generate a partial workbook.
                    foreach (DataRow row in department)
                    {
                        string sectionId = Convert.ToString(row["SectionID"]).Trim();
                        string logType = Convert.ToString(row["LogType"]).Trim();
                        SafeSqlLiteral(sectionId, 50, "SectionID transaksi");
                        SafeSqlLiteral(logType, 10, "LogType transaksi");
                        if (String.Equals(sectionId, "ALL", StringComparison.OrdinalIgnoreCase) ||
                            sectionId.Any(Char.IsControl) || logType.Any(Char.IsControl))
                            throw new InvalidOperationException("SectionID/LogType transaksi tidak valid.");
                    }

                    string prefix = "Scheduled_DailyLog_" + companyId + "_" + locationId + "_" +
                        profitCenterNo + "_" + periodDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + "_";
                    ReportFileResult result = SaveDailyLogFile(outputRoot, prefix, (pck, reportTime) =>
                    {
                        var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        var sections = department.GroupBy(r => Convert.ToString(r["SectionID"]).Trim(),
                            StringComparer.OrdinalIgnoreCase).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase);
                        foreach (var section in sections)
                        {
                            var logTypes = section.GroupBy(r => Convert.ToString(r["LogType"]).Trim(),
                                StringComparer.OrdinalIgnoreCase).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase);
                            foreach (var log in logTypes)
                            {
                                // Same existing 12-column summary and worksheet layout; no routing columns.
                                using (DataTable sheetData = CreateDailyLogSummary(log, periodDate))
                                {
                                    string sheetName = GetDailyLogSheetName(section.Key + " - " + log.Key, usedNames);
                                    CreateDailyLogWorksheet(pck, sheetName, sheetData, reportTime, companyId, userId);
                                }
                            }
                        }
                    });
                    result.ProfitCenterNo = profitCenterNo;
                    result.TechnicalMessage = String.Empty;
                    results.Add(result);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Trace.TraceError("Scheduled Daily Log ProfitCenterNo " + profitCenterNo + ": " + ex);
                    results.Add(new ReportFileResult
                    {
                        Success = false,
                        Status = "FAILED",
                        FileName = String.Empty,
                        StoragePath = String.Empty,
                        Message = "Gagal membuat scheduled Daily Log untuk Profit Center ini.",
                        TechnicalMessage = ex.ToString(),
                        ProfitCenterNo = profitCenterNo
                    });
                }
            }
            return results.ToArray();
        }

        // Scheduler entry point. EmployeeID is the HOD whose existing Daily Log
        // access is used, not a fabricated interactive session or the log creator.
        // Trusted server-side scheduler only; never expose as an HTTP endpoint.
        internal static ReportFileResult GenerateScheduledDailyLogXlsx(DailyLogReportRequest request)
        {
            if (request == null) throw new ArgumentNullException("request");
            if (request.PeriodDate > TodayDate.AddDays(1) || request.PeriodDate.Year < 1753)
                throw new ArgumentException("PeriodDate tidak valid.");

            string employeeId = request.EmployeeID;
            string loginSql = SafeSqlLiteral(employeeId, 10, "EmployeeID");
            DataTable rows = ReadDailyLogLoginRows(loginSql);
            if (rows.Rows.Count != 1)
                throw new UnauthorizedAccessException("Organisasi HRD atasan tidak unik atau tidak tersedia.");
            DataRow hod = rows.Rows[0];
            if (!Convert.ToBoolean(hod["IsInspecSpv"], CultureInfo.InvariantCulture))
                throw new UnauthorizedAccessException("EmployeeID bukan supervisor Daily Log aktif.");
            string companyId = Convert.ToString(hod["CompanyID"]).Trim();
            string locationId = Convert.ToString(hod["LocationID"]).Trim();
            string profitCenterNo = Convert.ToString(hod["ProfitCenterNo"]).Trim();
            string ownSection = Convert.ToString(hod["SectionID"]).Trim();
            string companySql = SafeSqlLiteral(companyId, 10, "CompanyID HRD");
            string locationSql = SafeSqlLiteral(locationId, 3, "LocationID HRD");
            SafeSqlLiteral(profitCenterNo, 20, "ProfitCenterNo HRD");
            SafeSqlLiteral(ownSection, 50, "SectionID HRD");
            if (ownSection.Equals("ALL", StringComparison.OrdinalIgnoreCase))
                throw new UnauthorizedAccessException("Section HRD atasan tidak valid.");

            var allowed = new HashSet<string>(StringComparer.Ordinal) { ownSection };
            if (hod["InspecUserID"] != DBNull.Value)
            {
                foreach (DataRow member in ReadDailyLogAllowedSectionRows(loginSql, companySql, locationSql).Rows)
                {
                    string code = Convert.ToString(member["SectionID"]).Trim();
                    if (code.Length == 0 || code.Equals("ALL", StringComparison.OrdinalIgnoreCase)) continue;
                    SafeSqlLiteral(code, 50, "SectionID master");
                    allowed.Add(code);
                }
            }

            var scopes = request.Scopes;
            var policies = new List<DailyLogPolicy>();
            string[] hrScope = { employeeId, companyId, locationId, profitCenterNo, ownSection };
            // Validate EVERY requested tuple before creating any file. Existing HRD
            // authorization supports only one profit center per active employee.
            foreach (DailyLogReportScope scope in scopes)
            {
                if (!String.Equals(scope.CompanyID, companyId, StringComparison.Ordinal) ||
                    !String.Equals(scope.LocationID, locationId, StringComparison.Ordinal) ||
                    !String.Equals(scope.ProfitCenterNo, profitCenterNo, StringComparison.Ordinal) ||
                    !allowed.Contains(scope.SectionID))
                    throw new UnauthorizedAccessException("Scope laporan tidak sesuai hak akses HRD atasan.");
                DailyLogPolicy policy = ReadDailyLogSectionPolicy(hrScope, scope.SectionID);
                if (policy == null)
                    throw new InvalidOperationException("Konfigurasi Daily Log belum tersedia untuk Section " + scope.SectionID + ".");
                policies.Add(policy);
            }

            // No folder argument from scheduler. App_Data is not directly served by ASP.NET.
            // The scheduler host must restrict filesystem ACLs and clean up after sending.
            string outputRoot = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "App_Data", "ScheduledDailyLog");
            return SaveDailyLogFile(outputRoot, "Scheduled_DailyLog_", (pck, reportTime) =>
            {
                var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < scopes.Length; i++)
                {
                    DailyLogReportScope scope = scopes[i];
                    DailyLogPolicy policy = policies[i];
                    int total, page, maxPage;
                    // Scheduler did not supply LogType: use the configured default.
                    DataTable data = GetSummaryActivityDataCore(true, request.PeriodDate,
                        employeeId, policy.DefaultLogType, SafeSqlLiteral(scope.SectionID, 50, "SectionID"),
                        policy, "", 1, out total, out page, out maxPage);
                    // Existing authorization intentionally reads members across locations.
                    string sheetName = GetDailyLogSheetName(scope.ProfitCenterNo + " - " + scope.SectionID, usedNames);
                    CreateDailyLogWorksheet(pck, sheetName, data, reportTime, scope.CompanyID, employeeId);
                }
            });
        }

        // Both the original Download button and R_Report use this same writer.
        // All sheet grouping, layout, and file creation remain in Daily Log.
        private static ReportFileResult SaveDailyLogWorkbook(
            DataTable dt, string companyId, string locationId, string sectionId, string userId)
        {
            return SaveDailyLogFile(GF.Path_FolerView(), "[" + userId + "]_INSPEC_DailyLogEmployee_" +
                companyId + locationId + "_", (pck, reportTime) =>
                {
                    var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    if (String.Equals(sectionId, "ALL", StringComparison.Ordinal) && dt.Rows.Count > 0)
                    {
                        var groups = dt.AsEnumerable()
                            .GroupBy(r => Convert.ToString(r["SectionID"]).Trim(), StringComparer.Ordinal)
                            .OrderBy(g => g.Key, StringComparer.Ordinal);

                        foreach (var group in groups)
                        {
                            DataTable sheetData = group.CopyToDataTable();
                            CreateDailyLogWorksheet(pck, GetDailyLogSheetName(group.Key, usedNames),
                                sheetData, reportTime, companyId, userId);
                        }
                    }
                    else
                    {
                        CreateDailyLogWorksheet(pck, GetDailyLogSheetName(sectionId, usedNames),
                            dt, reportTime, companyId, userId);
                    }
                });
        }

        private static ReportFileResult SaveDailyLogFile(string root, string filePrefix,
            Action<ExcelPackage, DateTime> writeWorkbook)
        {
            string storagePath = null;
            try
            {
                DateTime reportTime = GF.DBSDatetime();
                if (String.IsNullOrWhiteSpace(root))
                    throw new InvalidOperationException("Folder output Daily Log belum dikonfigurasi.");
                root = Path.GetFullPath(root);
                string fileName = filePrefix + reportTime.ToString(GF.FormatDateTime2) +
                    "_" + Guid.NewGuid().ToString("N") + ".xlsx";
                if (fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                    fileName.IndexOfAny(new char[] { '/', '\\', ':' }) >= 0 ||
                    !String.Equals(Path.GetFileName(fileName), fileName, StringComparison.Ordinal))
                    throw new InvalidOperationException("Nama file Daily Log tidak valid.");

                Directory.CreateDirectory(root);
                storagePath = Path.Combine(root, fileName);
                using (ExcelPackage pck = new ExcelPackage(new FileInfo(storagePath)))
                {
                    writeWorkbook(pck, reportTime);
                    pck.Save();
                }

                FileInfo created = new FileInfo(storagePath);
                if (!created.Exists || created.Length == 0)
                    throw new IOException("File Excel tidak tersimpan atau kosong.");
                return new ReportFileResult
                {
                    Success = true,
                    Status = "SUCCESS",
                    FileName = fileName,
                    StoragePath = storagePath,
                    Message = "Excel Daily Log berhasil dibuat."
                };
            }
            catch
            {
                if (!String.IsNullOrEmpty(storagePath))
                {
                    try { if (File.Exists(storagePath)) File.Delete(storagePath); }
                    catch (Exception cleanupEx)
                    { System.Diagnostics.Trace.TraceWarning(cleanupEx.ToString()); }
                }
                throw;
            }
        }

        protected void btnDownloadExcel_Click(object sender, EventArgs e)
        {
            if (!OrganizationReady || organizationChanged)
            {
                ScriptManager.RegisterStartupScript(upLogAktivitas, upLogAktivitas.GetType(),
                    "CancelDailyLogExcel", "if(window.dailyLogPopup && !window.dailyLogPopup.closed){window.dailyLogPopup.close();}", true);
                return;
            }
            ReportFileResult result = null;
            try
            {
                int total, page, maxPage;
                DataTable dt = GetSummaryActivityData(true, out total, out page, out maxPage);
                result = SaveDailyLogWorkbook(dt, loginScope[1], loginScope[2],
                    policySection, Master.Mn_UserID);
                string fileUrl = GF.Url_FolerView().TrimEnd('/') + "/" + Uri.EscapeDataString(result.FileName);
                ScriptManager.RegisterStartupScript(upLogAktivitas, upLogAktivitas.GetType(),
                                                    "DownloadExcel", "if (window.dailyLogPopup && !window.dailyLogPopup.closed) {" +
                                                                        "    window.dailyLogPopup.location.href = '" +
                                                                                HttpUtility.JavaScriptStringEncode(fileUrl) + "';" +
                                                                        "    window.dailyLogPopup.focus();" +
                                                                        "} else {" +
                                                                        "    var link=document.getElementById('laExcelReadyLink');" +
                                                                        "    var box=document.getElementById('laExcelReady');" +
                                                                        "    if(!link || !box){box=document.createElement('div');box.id='laExcelReady';" +
                                                                        "    link=document.createElement('a');link.id='laExcelReadyLink';" +
                                                                        "    link.appendChild(document.createTextNode('Buka / unduh Excel'));box.appendChild(link);" +
                                                                        "    document.getElementById('" + HttpUtility.JavaScriptStringEncode(btnDownloadExcel.ClientID) + "').parentNode.appendChild(box);}" +
                                                                        "    link.href='" + HttpUtility.JavaScriptStringEncode(fileUrl) + "';" +
                                                                        "    link.target='_blank';link.rel='noopener noreferrer';box.style.display='block';" +
                                                                        "}", true);
            }
            catch (Exception ex)
            {
                Trace.Warn("LogAktivitas", "Export Excel gagal", ex);
                if (result != null && result.Success && !String.IsNullOrEmpty(result.StoragePath))
                {
                    try { File.Delete(result.StoragePath); }
                    catch (Exception cleanupEx) { Trace.Warn("LogAktivitas", "Pembersihan file gagal", cleanupEx); }
                }
                ShowNotice("Gagal mengunduh Excel", "Terjadi kendala saat membuat laporan. Silakan coba lagi.", true);
            }
        }
    }
}
