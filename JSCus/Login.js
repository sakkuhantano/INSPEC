// Login only needs lightweight session helpers on the public sign-in screen.
// The full INSPEC helper bundle is loaded after authentication succeeds.
function getLoginData() {
    try {
        var encoded = localStorage.getItem("loginData");
        return encoded ? JSON.parse(atob(encoded)) : null;
    } catch (error) {
        console.error("Invalid loginData:", error);
        return null;
    }
}

async function validateSession(browserGuid, serverGuid, token) {
    try {
        const response = await fetch("Login.aspx/ValidateSession", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({
                browserGuid: browserGuid,
                serverGuid: serverGuid,
                token: token
            })
        });
        if (!response.ok) {
            console.error("Session validation HTTP error:", response.status);
            return null;
        }
        const result = await response.json();
        return result.d === true;
    } catch (error) {
        console.error("validateSession error:", error);
        return null;
    }
}

var gfcFoLoadPromise = null;
function ensureGfcFoLoaded() {
    if (typeof window.initIndexedDB === "function" &&
        typeof window.saveCompanyList === "function" &&
        typeof window.setLoginData === "function" &&
        typeof window.setLastSyncData === "function") {
        return Promise.resolve();
    }

    if (!gfcFoLoadPromise) {
        gfcFoLoadPromise = new Promise(function (resolve, reject) {
            var script = document.createElement("script");
            script.src = "JSCus/GFC_FO.js";
            script.async = true;
            script.onload = function () {
                if (typeof window.initIndexedDB === "function" &&
                    typeof window.saveCompanyList === "function" &&
                    typeof window.setLoginData === "function" &&
                    typeof window.setLastSyncData === "function") {
                    resolve();
                } else {
                    gfcFoLoadPromise = null;
                    reject(new Error("INSPEC helper bundle loaded without required login functions."));
                }
            };
            script.onerror = function () {
                gfcFoLoadPromise = null;
                reject(new Error("Unable to load INSPEC helper bundle."));
            };
            document.body.appendChild(script);
        });
    }
    return gfcFoLoadPromise;
}

// DOM Elements
const txt_Login_UserID = document.getElementById('txt_Login_UserID');
const passwordInput = document.getElementById('txt_Login_Password');
const passwordToggle = document.getElementById('passwordToggle');
const passwordIcon = document.getElementById('passwordIcon');
const loginButton = document.getElementById('btn_Login');

// Accept only a same-origin URL inside this INSPEC application.
// The server sends an app-relative ReturnUrl such as ~/Secure/page.aspx?date=...
function getSafeLoginReturnUrl() {
    try {
        var query = new URLSearchParams(window.location.search);
        var candidate = query.get("ReturnUrl") || query.get("returnUrl");
        if (!candidate) return "";

        candidate = candidate.trim();
        if (!candidate || /[\\\u0000-\u001f]/.test(candidate)) return "";

        var loginPath = window.location.pathname || "/";
        var appRootPath = loginPath.substring(0, loginPath.lastIndexOf("/") + 1);
        var appRootUrl = new URL(appRootPath, window.location.origin);

        if (candidate.indexOf("~/") === 0)
            candidate = appRootPath + candidate.substring(2);

        var target = new URL(candidate, appRootUrl);
        if (target.origin !== window.location.origin) return "";
        if (target.pathname.toLowerCase().indexOf(appRootUrl.pathname.toLowerCase()) !== 0) return "";

        var loginPagePath = new URL("Login.aspx", appRootUrl).pathname.toLowerCase();
        if (target.pathname.toLowerCase() === loginPagePath) return "";

        return target.pathname + target.search + target.hash;
    } catch (error) {
        console.warn("Ignoring invalid INSPEC ReturnUrl:", error);
        return "";
    }
}

var loginReturnUrl = getSafeLoginReturnUrl();

function redirectAfterLogin() {
    window.location.href = loginReturnUrl || "Secure/dashboard.aspx";
}

//const btnText = document.getElementById('btnText');
//const btnIcon = document.getElementById('btnIcon');
//const btnSpinner = document.getElementById('btnSpinner');

// Initialize the application
document.addEventListener('DOMContentLoaded', function() {
    txt_Login_UserID.focus();
});

window.addEventListener("load", async function () {
    var query = new URLSearchParams(window.location.search);
    var cameFromExpiredRedirect = query.get("session") === "expired";

    // Portal-selected identity takes precedence over a cached INSPEC session.
    var infoID = query.get("InfoID");
    if (infoID) {
        window.history.replaceState({}, document.title, window.location.pathname);
        F_LoginByPortal(infoID);
        return;
    }

    // A protected page has explicitly rejected this browser session.
    // Latch the block in sessionStorage before cleaning the URL, so refreshing
    // this tab cannot trigger another automatic Login -> Dashboard -> Login loop.
    if (cameFromExpiredRedirect) {
        try { sessionStorage.setItem("INSPEC_LOGIN_BLOCK_AUTO", "1"); } catch (e) { }
        window.history.replaceState({}, document.title, window.location.pathname);
    }

    var blockedAutoLogin = false;
    try { blockedAutoLogin = sessionStorage.getItem("INSPEC_LOGIN_BLOCK_AUTO") === "1"; } catch (e) { }
    if (blockedAutoLogin) {
        showToast("Sesi sebelumnya ditolak. Silakan login kembali.", "warning", 6000);
        return;
    }

    var data = getLoginData();
    if (data) {
        var success = await validateSession(data.browserGuid, data.serverGuid, data.token);
        if (success === true) {
            // Do not enter the protected area until the browser proves that it
            // accepted and sends back the HttpOnly authentication cookie.
            var cookieReady = await confirmSessionCookie(data.token);
            if (cookieReady === true) {
                redirectAfterLogin();
            } else {
                showToast("Cookie sesi belum diterima browser. Silakan refresh atau login kembali.", "warning", 6000);
            }
            return;
        } else if (success === false) {
            // Only discard cached credentials after the server confirms that
            // this exact session is invalid or has been revoked.
            localStorage.removeItem("loginData");
            if (cameFromExpiredRedirect) {
                showToast("Sesi login telah berakhir. Silakan login kembali.", "warning", 5000);
            }
        } else if (cameFromExpiredRedirect) {
            // A network/server error is not proof that the session expired.
            showToast("Belum dapat memvalidasi sesi. Periksa koneksi lalu coba lagi.", "warning", 5000);
        }
        // If validation fails due to a network/server error (null), retain
        // loginData so a temporary outage does not sign the user out.
    } else if (cameFromExpiredRedirect) {
        showToast("Sesi login telah berakhir. Silakan login kembali.", "warning", 5000);
    }
});

async function confirmSessionCookie(token) {
    try {
        const response = await fetch("Login.aspx/ConfirmSessionCookie", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ token: token })
        });
        if (!response.ok) return null;
        const result = await response.json();
        return result.d === true;
    } catch (err) {
        console.error("confirmSessionCookie error:", err);
        return null;
    }
}

// Toggle Password Visibility
passwordToggle.addEventListener('click', function() {
    const type = passwordInput.getAttribute('type') === 'password' ? 'text' : 'password';
    passwordInput.setAttribute('type', type);

    // Toggle icon
    if (type === 'text') {
        //passwordIcon.classList.remove('bi-eye-slash');
        //passwordIcon.classList.add('bi-eye');
        passwordIcon.classList.remove('bi-eye-slash-fill');
        passwordIcon.classList.add('bi-eye-fill');
    } else {
        //passwordIcon.classList.remove('bi-eye');
        //passwordIcon.classList.add('bi-eye-slash');
        passwordIcon.classList.remove('bi-eye-fill');
        passwordIcon.classList.add('bi-eye-slash-fill');
    }
});


//txt_Login_UserID.addEventListener('keydown', handleEnterLogin);
txt_Login_UserID.addEventListener('keydown', function (e) {
    if (e.key === 'Enter') {
        e.preventDefault(); 
        //hideNumpad();

        setTimeout(() => {
            passwordInput.focus();
            //showNumpad(passwordInput); 
        }, 50);
    }
});
passwordInput.addEventListener('keydown', function (e) {
    if (e.key === 'Enter') {
        e.preventDefault();
        F_Login();
    }
});


 // Login from the main portal using its one-time SysWebInfo ticket.
function F_LoginByPortal(infoID) {
    loginButton.classList.add('btn-loading');
    loginButton.disabled = true;
    var browserGuid = getBrowserGuid();
    var deviceName = navigator.userAgent;

    fetch('Login.aspx/F_LoginByInfoID', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
            infoID: infoID,
            p_browserGuid: browserGuid,
            p_deviceName: deviceName
        })
    })
    .then(response => response.json())
    .then(async result => {
        const data = result.d;
        if (data.success) {
            await ensureGfcFoLoaded();
            var obj = {
                userid: data.userid || "",
                browserGuid: browserGuid,
                serverGuid: data.serverguid,
                token: data.token,
                username: data.username,
                curcompany: data.curcompany,
                companylist: data.companylist,
                curcompanyname: data.curcompanyname,
                employeeid: data.employeeid,
                menus: data.menus || [],
                role: data.role,
                jobtitle: data.jobtitle,
                email: data.email,
                profitcenter: data.profitcenter,
                theme: data.theme,
                section: data.section,
                lastsyncw: "",
                lastMeterPeriod: "",
                lastMeterSync: "1900-01-02"
            };
            setLoginData(obj);
            await initIndexedDB();
            await saveCompanyList(data.companylist);
            if (data.curcompany) {
                const parts = data.curcompany.split(';');
                if (parts.length === 2) await setLastSyncData(parts[0], parts[1]);
            }
            var cookieReady = await confirmSessionCookie(data.token);
            if (!cookieReady) {
                showToast("Login berhasil, tetapi cookie sesi belum diterima browser. Silakan coba lagi.", "warning", 6000);
                F_PS();
                return;
            }
            try { sessionStorage.removeItem("INSPEC_LOGIN_BLOCK_AUTO"); } catch (e) { }
            showToast(data.message || "Login successful");
            redirectAfterLogin();
        } else {
            showToast(data.message || "Portal login failed", 'error');
            F_PS();
        }
    })
    .catch(err => {
        console.error(err);
        showToast('Server error, try again', 'error');
        F_PS();
    });
}

// Login Button Handler
loginButton.addEventListener('click', function() {
    F_Login();
});

// Prepare screen
function F_PS() {
    loginButton.classList.remove('btn-loading');
    loginButton.disabled = false;
}

// Process Login
function generateGUID() {
    return 'xxxxxxxx-xxxx-4xxx-yxxx-xxxxxxxxxxxx'
        .replace(/[xy]/g, function (c) {
            var r = Math.random() * 16 | 0;
            var v = c === 'x'
                ? r
                : (r & 0x3 | 0x8);
            return v.toString(16);
        });
}

// Keep a stable ID for this browser profile so its sync watermarks remain
// independent from the same NIK logged in on another PC/browser.
function getBrowserGuid() {
    var key = "INSPEC_BROWSER_GUID";
    try {
        var value = localStorage.getItem(key);
        if (!value) {
            value = generateGUID();
            localStorage.setItem(key, value);
        }
        return value;
    } catch (ignore) {
        return generateGUID();
    }
}

function F_Login() {
    const userid = txt_Login_UserID.value.trim();
    const password = passwordInput.value.trim();
                
    if (!userid) {
        showToast('Please fill in username', 'error');
        txt_Login_UserID.focus();
        return;
    }

    //if (!password) {
    //    showToast('Please fill in password', 'error');
    //    passwordInput.focus();
    //    return;
    //}

    // Show loading
    loginButton.classList.add('btn-loading');
    loginButton.disabled = true;
    //var browserGuid = crypto.randomUUID();
    var browserGuid = getBrowserGuid();
    var deviceName = navigator.userAgent;
    
    fetch('Login.aspx/F_Login', {
        method: 'POST',
        headers: {
            'Content-Type': 'application/json'
        },
        body: JSON.stringify({ 
            p_userid: userid,
            p_password: password,
            p_browserGuid: browserGuid,
            p_deviceName: deviceName
        })
    })
    .then(response => response.json())
    .then(async result => {
        const data = result.d;

        if (data.success) {
            await ensureGfcFoLoaded();
            var obj = {
                userid: userid,
                browserGuid: browserGuid,
                serverGuid: data.serverguid,
                token: data.token,
                username: data.username,
                curcompany: data.curcompany,
				companylist: data.companylist,
                curcompanyname: data.curcompanyname,
                employeeid: data.employeeid,
                menus: data.menus || [],
                role: data.role,
                jobtitle: data.jobtitle,
                email: data.email,
                profitcenter: data.profitcenter,
                theme: data.theme,
				section: data.section,
                lastsyncw : "",
                lastMeterPeriod : "",
                lastMeterSync : "1900-01-02"
            };

            setLoginData(obj);
            //var encoded = btoa(JSON.stringify(obj));
            //localStorage.setItem("loginData", encoded);
            // INIT DB
            await initIndexedDB();

            // SIMPAN COMPANY
            await saveCompanyList(data.companylist);
            
            const [companyId, locationId] = data.curcompany.split(';');
            await setLastSyncData(companyId, locationId);

            //await getEmployees();
            var cookieReady = await confirmSessionCookie(data.token);
            if (!cookieReady) {
                showToast("Login berhasil, tetapi cookie sesi belum diterima browser. Silakan coba lagi.", "warning", 6000);
                F_PS();
                return;
            }
            try { sessionStorage.removeItem("INSPEC_LOGIN_BLOCK_AUTO"); } catch (e) { }
            showToast(data.message);
            redirectAfterLogin();
        } else {
                        
            showToast(data.message, 'error');
        }
                    
        F_PS();
    })
    .catch(err => {
        console.error(err);
        showToast('Server error, try again', 'error');

        F_PS();
    });
}

//window.addEventListener("load", function() {
//    checkLogin();
//    setInterval(function () {
//        checkLogin();
//    }, 60000);
//});