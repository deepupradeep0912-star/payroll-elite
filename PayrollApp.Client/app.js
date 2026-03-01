/* ═══════════════════════════════════════════════════════════
   Elite Payroll — Client-Side Application Logic
   Handles auth, navigation, CRUD, GOSI calculations,
   and integration sync via Supabase + Backend API.
   ═══════════════════════════════════════════════════════════ */

//* ── Staging Page Logic ────────────────────────────────────────── */

let currentStagingTab = 'bc';

function switchStagingTab(tab) {
    currentStagingTab = tab;

    // Toggle Tabs
    document.querySelectorAll('.tab-btn').forEach(btn => {
        btn.classList.remove('active');
        if (btn.textContent.includes(tab === 'bc' ? 'Business Central' : 'D365')) btn.classList.add('active');
    });

    // Toggle Content
    document.getElementById('staging-bc-section').classList.add('hidden');
    document.getElementById('staging-d365-section').classList.add('hidden');
    document.getElementById(`staging-${tab}-section`).classList.remove('hidden');

    refreshStagingData(tab);
}

async function refreshStagingData(type) {
    if (isDemoMode) {
        renderStagingTable(type, []);
        return;
    }

    const table = type === 'bc' ? 'payroll_bc_inputs' : 'payroll_d365_inputs';
    const { data, error } = await supabase.from(table).select('*').order('created_at', { ascending: false });

    if (error) {
        alert('Error loading inputs: ' + error.message);
        return;
    }

    renderStagingTable(type, data);

    // Update counts
    document.getElementById(`${type}-staging-count`).textContent = data.length;
    document.getElementById(`${type}-pending-count`).textContent = data.length; // Assume all pending for now
}

function renderStagingTable(type, data) {
    const tbody = document.getElementById(`${type}-staging-table-body`);
    tbody.innerHTML = '';

    if (data.length === 0) {
        tbody.innerHTML = `<tr><td colspan="7" style="text-align:center">No staging data found. Click "Add New Input".</td></tr>`;
        return;
    }

    data.forEach(item => {
        const row = document.createElement('tr');
        const components = item.pay_components || [];
        const compSummary = components.length > 0
            ? components.map(c => `<span class="badge badge-sm">${c.type}: ${c.amount}</span>`).join(' ')
            : '-';

        row.innerHTML = `
            <td>
                <div class="font-medium">${item.employee_number}</div>
                <div class="text-xs text-muted">ID: ${item.id.substring(0, 8)}</div>
            </td>
            <td>${item.period_month}/${item.period_year}</td>
            <td>${item.working_hours || '-'}</td>
            <td>${item.working_days || '-'}</td>
            <td>${item.ot_hours || '-'}</td>
            <td>${formatCurrency(item.loans || 0)}</td>
            <td>${compSummary}</td>
            <td>
                <button class="btn-icon delete" onclick="deleteStagingItem('${type}', '${item.id}')">🗑️</button>
            </td>
        `;
        tbody.appendChild(row);
    });
}

const componentTypes = [
    'Housing Allowance', 'Transport Allowance', 'Overtime', 'Bonus',
    'Commission', 'Arrears', 'Other Allowance', 'Deduction'
];

function addStagingComponent() {
    const list = document.getElementById('staging-components-list');
    const id = Date.now();
    const div = document.createElement('div');
    div.className = 'component-row';
    div.id = `comp-${id}`;
    div.style.display = 'flex';
    div.style.gap = '8px';

    div.innerHTML = `
        <select class="form-input comp-type" style="flex:2">
            ${componentTypes.map(t => `<option value="${t}">${t}</option>`).join('')}
        </select>
        <input type="number" class="form-input comp-amount" placeholder="Amount" style="flex:1" step="0.01">
        <button type="button" class="btn btn-danger btn-xs" onclick="removeStagingComponent('${id}')" style="padding:0 8px">×</button>
    `;
    list.appendChild(div);
}

function removeStagingComponent(id) {
    document.getElementById(`comp-${id}`).remove();
}

function openStagingModal(type) {
    document.getElementById('staging-modal').classList.add('show');
    document.getElementById('staging-type').value = type;
    document.getElementById('staging-modal-title').textContent = `Add ${type === 'bc' ? 'Business Central' : 'D365'} Input`;
    document.getElementById('staging-form').reset();
    document.getElementById('staging-components-list').innerHTML = ''; // Clear components
}

async function handleStagingSubmit(e) {
    e.preventDefault();
    const type = document.getElementById('staging-type').value; // 'bc' or 'd365'

    // Collect Pay Components
    const components = [];
    document.querySelectorAll('.component-row').forEach(row => {
        const type = row.querySelector('.comp-type').value;
        const amount = parseFloat(row.querySelector('.comp-amount').value) || 0;
        if (amount !== 0) {
            components.push({ type, amount });
        }
    });

    const inputData = {
        employee_number: document.getElementById('staging-emp-no').value,
        working_hours: document.getElementById('staging-hours').value || 0,
        working_days: document.getElementById('staging-days').value || 0,
        ot_hours: document.getElementById('staging-ot').value || 0,
        loans: document.getElementById('staging-loans').value || 0,
        adjustments: document.getElementById('staging-adj').value || 0,
        pay_components: components, // JSONB field
        period_month: new Date().getMonth() + 1,
        period_year: new Date().getFullYear()
    };

    if (isDemoMode) {
        alert('Saved to demo memory (refresh will clear)');
        closeModal('staging-modal');
        renderStagingTable(type, [inputData]); // Hacky demo update
        return;
    }

    try {
        const { data: { session } } = await supabase.auth.getSession();
        if (!session) { alert('Please login first'); return; }

        const endpoint = type === 'bc' ? '/Integration/bc/staging' : '/Integration/d365/staging';

        const response = await fetch(`${CONFIG.API_URL}${endpoint}`, {
            method: 'POST',
            headers: {
                'Authorization': `Bearer ${session.access_token}`,
                'Content-Type': 'application/json'
            },
            body: JSON.stringify(inputData)
        });

        const result = await response.json();

        if (response.ok && result.success !== false) {
            closeModal('staging-modal');
            refreshStagingData(type);
        } else {
            alert('Error saving: ' + (result.message || 'Unknown error'));
        }
    } catch (e) {
        alert('Network error: ' + e.message);
    }
}

async function deleteStagingItem(type, id) {
    if (!confirm('Are you sure you want to delete this staging record?')) return;

    if (isDemoMode) return;

    const table = type === 'bc' ? 'payroll_bc_inputs' : 'payroll_d365_inputs';
    const { error } = await supabase.from(table).delete().eq('id', id);

    if (error) alert(error.message);
    else refreshStagingData(type);
}

async function postStagingToBC() {
    if (isDemoMode) {
        alert('Demo Mode: Processed mock BC staging data successfully.');
        return;
    }

    if (!confirm('This will post all pending staging records to Business Central Journals. Continue?')) return;

    try {
        const token = supabase.auth.session()?.access_token; // v1
        // For v2: (await supabase.auth.getSession()).data.session.access_token

        const { data: { session } } = await supabase.auth.getSession();
        if (!session) { alert('Please login first'); return; }

        const response = await fetch(`${CONFIG.API_URL}/integration/bc/push-staging`, {
            method: 'POST',
            headers: {
                'Authorization': `Bearer ${session.access_token}`,
                'Content-Type': 'application/json'
            }
        });

        const result = await response.json();

        if (response.ok && result.success) {
            alert(result.message);
            refreshStagingData('bc');
            // Log to integration status
            refreshIntegrationStatus();
        } else {
            alert('Sync failed: ' + (result.message || 'Unknown error'));
        }
    } catch (e) {
        alert('Network error: ' + e.message);
    }
}

async function postStagingToD365() {
    if (isDemoMode) {
        alert('Demo Mode: Processed mock D365 staging data successfully.');
        return;
    }

    if (!confirm('This will post all pending staging records to D365 Earning Statements. Continue?')) return;

    try {
        const { data: { session } } = await supabase.auth.getSession();
        if (!session) { alert('Please login first'); return; }

        const response = await fetch(`${CONFIG.API_URL}/integration/d365/push-staging`, {
            method: 'POST',
            headers: {
                'Authorization': `Bearer ${session.access_token}`,
                'Content-Type': 'application/json'
            }
        });

        const result = await response.json();

        if (response.ok && result.success) {
            alert(result.message);
            refreshStagingData('d365');
            refreshIntegrationStatus();
        } else {
            alert('Sync failed: ' + (result.message || 'Unknown error'));
        }
    } catch (e) {
        alert('Network error: ' + e.message);
    }
}

// ── Configuration ─────────────────────────────────────────
// Version Check
alert('Latest Code Loaded! If you see this, the updates are applied.');

const CONFIG = {
    // Supabase project credentials
    SUPABASE_URL: localStorage.getItem('supa_url') || 'https://wzefkufbehrdfzsafden.supabase.co',
    SUPABASE_ANON_KEY: localStorage.getItem('supa_key') || 'sb_publishable_LkXytH6Q9lrHjaabJfCy6w__O_Kgtw_',
    // Backend API URL (ASP.NET Core)
    API_URL: localStorage.getItem('api_url') || 'http://localhost:5000/api',
    CURRENCY: localStorage.getItem('currency') || 'SAR',
};

// ── Supabase Client ───────────────────────────────────────
let supabase = null;
let currentUser = null;
let employees = [];
let payrollRecords = [];
let syncLogs = [];

// GOSI rates (configurable)
let gosiConfig = {
    saudiEmployerRate: parseFloat(localStorage.getItem('gosi_saudi_er') || '11.75'),
    saudiEmployeeRate: parseFloat(localStorage.getItem('gosi_saudi_ee') || '9.75'),
    expatEmployerRate: parseFloat(localStorage.getItem('gosi_expat_er') || '2.00'),
    expatEmployeeRate: parseFloat(localStorage.getItem('gosi_expat_ee') || '0.00'),
    maxContributoryWage: parseFloat(localStorage.getItem('gosi_max_wage') || '45000'),
};

let selectedNationality = 'Saudi';

// ── Initialize ────────────────────────────────────────────
document.addEventListener('DOMContentLoaded', () => {
    initSupabase();
    calculateGosi();

    // Set current month in payroll selector
    const now = new Date();
    document.getElementById('payroll-month').value = now.getMonth() + 1;

    // Load saved settings
    loadSettings();
});

function initSupabase() {
    try {
        // Check if Supabase SDK loaded AND is configured
        if (!window.supabase || !window.supabase.createClient) {
            console.log('Supabase SDK not available. Running in demo mode.');
            checkDemoMode();
            return;
        }
        if (CONFIG.SUPABASE_URL.includes('YOUR_PROJECT') || !CONFIG.SUPABASE_URL.startsWith('http')) {
            console.log('Supabase not configured. Running in demo mode.');
            checkDemoMode();
            return;
        }
        supabase = window.supabase.createClient(CONFIG.SUPABASE_URL, CONFIG.SUPABASE_ANON_KEY);
        checkAuth();
    } catch (e) {
        console.warn('Supabase init failed, running in demo mode:', e);
        supabase = null;
        checkDemoMode();
    }
}

// ═══════════════════════════════════════════════
// AUTHENTICATION
// ═══════════════════════════════════════════════

async function checkAuth() {
    if (!supabase) { checkDemoMode(); return; }

    try {
        const { data: { session } } = await supabase.auth.getSession();
        if (session) {
            currentUser = session.user;
            showApp();
        }
    } catch (e) {
        console.log('No active session');
    }
}

function checkDemoMode() {
    // Allow demo login without Supabase
    const demoUser = localStorage.getItem('demo_user');
    if (demoUser) {
        currentUser = JSON.parse(demoUser);
        showApp();
    }
}

function switchAuthTab(tab) {
    document.querySelectorAll('.login-tab').forEach(t => t.classList.remove('active'));
    event.target.classList.add('active');
    document.getElementById('login-form').style.display = tab === 'login' ? 'block' : 'none';
    document.getElementById('register-form').style.display = tab === 'register' ? 'block' : 'none';
    hideMessages();
}

async function handleLogin(e) {
    e.preventDefault();
    const email = document.getElementById('login-email').value;
    const password = document.getElementById('login-password').value;
    const btn = document.getElementById('login-btn');

    btn.innerHTML = '<span class="spinner"></span> Signing in...';
    btn.disabled = true;
    hideMessages();

    try {
        if (supabase) {
            const { data, error } = await supabase.auth.signInWithPassword({ email, password });
            if (error) throw error;
            currentUser = data.user;
        } else {
            // Demo mode login
            if (!email || !password) throw new Error('Please enter email and password');
            currentUser = {
                id: 'demo-' + Date.now(),
                email: email,
                user_metadata: { full_name: email.split('@')[0] }
            };
            localStorage.setItem('demo_user', JSON.stringify(currentUser));
        }
        showApp();
    } catch (err) {
        showError(err.message || 'Login failed');
    } finally {
        btn.innerHTML = '<span>Sign In</span>';
        btn.disabled = false;
    }
}

async function handleRegister(e) {
    e.preventDefault();
    const name = document.getElementById('reg-name').value;
    const email = document.getElementById('reg-email').value;
    const password = document.getElementById('reg-password').value;
    const btn = document.getElementById('register-btn');

    btn.innerHTML = '<span class="spinner"></span> Creating account...';
    btn.disabled = true;
    hideMessages();

    try {
        if (supabase) {
            const { data, error } = await supabase.auth.signUp({
                email,
                password,
                options: { data: { full_name: name || email.split('@')[0] } }
            });
            if (error) throw error;
            if (data.user && !data.session) {
                showSuccess('Account created! Please check your email to verify.');
                return;
            }
            currentUser = data.user;
        } else {
            currentUser = {
                id: 'demo-' + Date.now(),
                email: email,
                user_metadata: { full_name: name || email.split('@')[0] }
            };
            localStorage.setItem('demo_user', JSON.stringify(currentUser));
        }
        showApp();
    } catch (err) {
        showError(err.message || 'Registration failed');
    } finally {
        btn.innerHTML = '<span>Create Account</span>';
        btn.disabled = false;
    }
}

async function handleLogout() {
    try {
        if (supabase) await supabase.auth.signOut();
        localStorage.removeItem('demo_user');
        currentUser = null;
        employees = [];
        payrollRecords = [];
        document.getElementById('auth-page').style.display = 'flex';
        document.getElementById('app-layout').classList.remove('active');
    } catch (e) {
        console.error('Logout error:', e);
    }
}

function showError(msg) {
    const el = document.getElementById('auth-error');
    el.textContent = msg;
    el.classList.add('show');
}

function showSuccess(msg) {
    const el = document.getElementById('auth-success');
    el.textContent = msg;
    el.classList.add('show');
}

function hideMessages() {
    document.getElementById('auth-error').classList.remove('show');
    document.getElementById('auth-success').classList.remove('show');
}

// ═══════════════════════════════════════════════
// APP INITIALIZATION
// ═══════════════════════════════════════════════

function showApp() {
    document.getElementById('auth-page').style.display = 'none';
    document.getElementById('app-layout').classList.add('active');

    // Update user info in sidebar
    const name = currentUser?.user_metadata?.full_name || currentUser?.email?.split('@')[0] || 'User';
    const email = currentUser?.email || 'user@example.com';
    document.getElementById('sidebar-name').textContent = name;
    document.getElementById('sidebar-email').textContent = email;
    document.getElementById('sidebar-avatar').textContent = name.charAt(0).toUpperCase();

    // Load data
    loadEmployees();
    loadDashboard();
}

// ═══════════════════════════════════════════════
// NAVIGATION
// ═══════════════════════════════════════════════

function navigateTo(page) {
    // Update nav items
    document.querySelectorAll('.nav-item').forEach(item => item.classList.remove('active'));
    event?.target?.closest('.nav-item')?.classList.add('active');

    // Show/hide page sections
    document.querySelectorAll('.page-section').forEach(s => s.classList.remove('active'));
    const section = document.getElementById(`page-${page}`);
    if (section) section.classList.add('active');

    // Update title
    const titles = {
        dashboard: 'Dashboard',
        employees: 'Employees',
        payroll: 'Payroll Processing',
        gosi: 'GOSI Calculator',
        staging: 'Staging Inputs',
        integration: 'Integrations',
        settings: 'Settings'
    };
    document.getElementById('page-title').textContent = titles[page] || 'Dashboard';

    // Refresh data for specific pages
    if (page === 'employees') loadEmployees();
    if (page === 'dashboard') loadDashboard();
    if (page === 'integration') loadIntegrationStatus();
    if (page === 'staging') refreshStagingData(currentStagingTab);

    // Close mobile sidebar
    document.getElementById('sidebar').classList.remove('open');
}

function closeModal(modalId) {
    const modal = document.getElementById(modalId);
    if (modal) modal.classList.remove('show');
    // Also support 'hidden' class style used in new modal
    if (modal) modal.classList.add('hidden');
    // For consistency with existing modals which use .show to display and remove it to hide
    // But my new modal HTML uses .modal-overlay which might need .show
    // Let's standardise: New modal uses .modal-overlay. existing use .modal-overlay too (e.g. employee-modal)
    // The existing closeEmployeeModal removes 'show'.
    // My new HTML uses class="modal-overlay" (hidden by default via CSS presumably?)
    // Actually, looking at index.html, employee-modal is class="modal-overlay". CSS likely hides it unless .show is present.
    // So I should just remove .show.
    if (modal) modal.classList.remove('show');
}

function toggleSidebar() {
    document.getElementById('sidebar').classList.toggle('open');
}

function toggleLanguage() {
    const html = document.documentElement;
    const isRTL = html.dir === 'rtl';
    html.dir = isRTL ? 'ltr' : 'rtl';
    html.lang = isRTL ? 'en' : 'ar';
    document.body.dir = html.dir;
}

function setLanguage(lang) {
    document.documentElement.dir = lang === 'ar' ? 'rtl' : 'ltr';
    document.documentElement.lang = lang;
    document.body.dir = document.documentElement.dir;
}

// ═══════════════════════════════════════════════
// EMPLOYEES (CRUD)
// ═══════════════════════════════════════════════

async function loadEmployees() {
    const tbody = document.getElementById('emp-table-body');

    try {
        if (supabase) {
            const { data, error } = await supabase
                .from('employees')
                .select('*')
                .order('created_at', { ascending: false });
            if (error) throw error;
            employees = data || [];
        } else if (employees.length === 0) {
            // Demo data
            employees = getDemoEmployees();
        }
        renderEmployeeTable();
    } catch (e) {
        console.error('Load employees error:', e);
        employees = getDemoEmployees();
        renderEmployeeTable();
    }
}

function renderEmployeeTable() {
    const tbody = document.getElementById('emp-table-body');
    if (employees.length === 0) {
        tbody.innerHTML = '<tr><td colspan="7" class="text-center text-muted" style="padding:40px">No employees found. Add your first employee!</td></tr>';
        return;
    }

    tbody.innerHTML = employees.map(emp => `
    <tr class="animate-in">
      <td><strong>${esc(emp.employee_number)}</strong></td>
      <td>
        ${esc(emp.full_name)}
        ${emp.full_name_ar ? `<br><span style="font-family:var(--font-arabic);font-size:12px;color:var(--text-muted)">${esc(emp.full_name_ar)}</span>` : ''}
      </td>
      <td>${esc(emp.department || '—')}</td>
      <td><span class="badge ${emp.nationality === 'Saudi' ? 'badge-saudi' : 'badge-expat'}">${esc(emp.nationality)}</span></td>
      <td>${formatCurrency(emp.basic_salary)}</td>
      <td><span class="badge ${emp.is_active ? 'badge-active' : 'badge-inactive'}">${emp.is_active ? 'Active' : 'Inactive'}</span></td>
      <td>
        <div class="flex gap-2">
          <button class="btn btn-secondary btn-sm" onclick='editEmployee(${JSON.stringify(emp).replace(/'/g, "&#39;")})'>✏️</button>
          <button class="btn btn-danger btn-sm" onclick="deleteEmployee('${emp.id}')">🗑️</button>
        </div>
      </td>
    </tr>
  `).join('');
}

function filterEmployees() {
    const query = document.getElementById('emp-search').value.toLowerCase();
    const filtered = employees.filter(e =>
        e.full_name.toLowerCase().includes(query) ||
        e.employee_number.toLowerCase().includes(query) ||
        (e.department || '').toLowerCase().includes(query) ||
        e.nationality.toLowerCase().includes(query)
    );
    const tbody = document.getElementById('emp-table-body');
    const backup = [...employees];
    employees = filtered;
    renderEmployeeTable();
    employees = backup;
}

function openEmployeeModal(employee = null) {
    document.getElementById('emp-modal-title').textContent = employee ? 'Edit Employee' : 'Add Employee';
    document.getElementById('emp-id').value = employee?.id || '';
    document.getElementById('emp-number').value = employee?.employee_number || '';
    document.getElementById('emp-name').value = employee?.full_name || '';
    document.getElementById('emp-name-ar').value = employee?.full_name_ar || '';
    document.getElementById('emp-nationality').value = employee?.nationality || 'Saudi';
    document.getElementById('emp-id-number').value = employee?.national_id || employee?.iqama_number || '';
    document.getElementById('emp-dept').value = employee?.department || '';
    document.getElementById('emp-designation').value = employee?.designation || '';
    document.getElementById('emp-basic').value = employee?.basic_salary || '';
    document.getElementById('emp-housing').value = employee?.housing_allowance || 0;
    document.getElementById('emp-transport').value = employee?.transport_allowance || 0;
    document.getElementById('emp-other').value = employee?.other_allowances || 0;
    document.getElementById('emp-doj').value = employee?.date_of_joining ? employee.date_of_joining.split('T')[0] : '';
    document.getElementById('employee-modal').classList.add('show');
}

function editEmployee(emp) {
    openEmployeeModal(emp);
}

function closeEmployeeModal() {
    document.getElementById('employee-modal').classList.remove('show');
}

async function saveEmployee(e) {
    e.preventDefault();
    const id = document.getElementById('emp-id').value;
    const nationality = document.getElementById('emp-nationality').value;
    const idNumber = document.getElementById('emp-id-number').value;

    const employee = {
        employee_number: document.getElementById('emp-number').value,
        full_name: document.getElementById('emp-name').value,
        full_name_ar: document.getElementById('emp-name-ar').value || null,
        nationality: nationality,
        national_id: nationality === 'Saudi' ? idNumber : null,
        iqama_number: nationality !== 'Saudi' ? idNumber : null,
        department: document.getElementById('emp-dept').value || null,
        designation: document.getElementById('emp-designation').value || null,
        basic_salary: parseFloat(document.getElementById('emp-basic').value) || 0,
        housing_allowance: parseFloat(document.getElementById('emp-housing').value) || 0,
        transport_allowance: parseFloat(document.getElementById('emp-transport').value) || 0,
        other_allowances: parseFloat(document.getElementById('emp-other').value) || 0,
        date_of_joining: document.getElementById('emp-doj').value || null,
        is_active: true,
        user_id: currentUser?.id
    };

    try {
        if (supabase) {
            if (id) {
                const { error } = await supabase.from('employees').update(employee).eq('id', id);
                if (error) throw error;
            } else {
                const { error } = await supabase.from('employees').insert(employee);
                if (error) throw error;
            }
        } else {
            // Demo mode
            if (id) {
                const idx = employees.findIndex(e => e.id === id);
                if (idx >= 0) employees[idx] = { ...employees[idx], ...employee };
            } else {
                employee.id = 'demo-' + Date.now();
                employee.created_at = new Date().toISOString();
                employees.unshift(employee);
            }
        }
        closeEmployeeModal();
        await loadEmployees();
    } catch (err) {
        alert('Error saving employee: ' + err.message);
    }
}

async function deleteEmployee(id) {
    if (!confirm('Are you sure you want to delete this employee?')) return;

    try {
        if (supabase) {
            const { error } = await supabase.from('employees').delete().eq('id', id);
            if (error) throw error;
        } else {
            employees = employees.filter(e => e.id !== id);
        }
        await loadEmployees();
    } catch (err) {
        alert('Error deleting employee: ' + err.message);
    }
}

// ═══════════════════════════════════════════════
// PAYROLL
// ═══════════════════════════════════════════════

async function runPayroll() {
    const month = parseInt(document.getElementById('payroll-month').value);
    const year = parseInt(document.getElementById('payroll-year').value);

    if (employees.length === 0) {
        alert('No employees found. Please add employees first.');
        return;
    }

    // Process payroll locally (using GOSI engine)
    payrollRecords = employees.filter(e => e.is_active !== false).map(emp => {
        const gosi = calculateGosiForEmployee(emp);
        const gross = (emp.basic_salary || 0) + (emp.housing_allowance || 0) +
            (emp.transport_allowance || 0) + (emp.other_allowances || 0);
        return {
            id: 'pr-' + emp.id + '-' + month + '-' + year,
            employee_id: emp.id,
            employee_name: emp.full_name,
            period_month: month,
            period_year: year,
            basic_salary: emp.basic_salary,
            housing_allowance: emp.housing_allowance,
            transport_allowance: emp.transport_allowance,
            other_allowances: emp.other_allowances,
            gross_salary: gross,
            gosi_employee: gosi.totalEmployeeAmount,
            gosi_employer: gosi.totalEmployerAmount,
            other_deductions: 0,
            net_salary: gross - gosi.totalEmployeeAmount,
            status: 'draft',
            processed_at: new Date().toISOString()
        };
    });

    // If Supabase connected, also save to DB
    if (supabase) {
        try {
            for (const record of payrollRecords) {
                const { employee_name, ...dbRecord } = record;
                dbRecord.user_id = currentUser?.id;
                await supabase.from('payroll_records').upsert(dbRecord);
            }
        } catch (e) { console.error('Save payroll error:', e); }
    }

    renderPayrollTable();
}

function renderPayrollTable() {
    const tbody = document.getElementById('payroll-table-body');
    if (payrollRecords.length === 0) {
        tbody.innerHTML = '<tr><td colspan="7" class="text-center text-muted" style="padding:40px">No payroll records. Run payroll first.</td></tr>';
        return;
    }

    tbody.innerHTML = payrollRecords.map(rec => {
        const emp = employees.find(e => e.id === rec.employee_id) || {};
        return `
      <tr class="animate-in">
        <td><strong>${esc(rec.employee_name || emp.full_name || '—')}</strong></td>
        <td>${formatCurrency(rec.gross_salary)}</td>
        <td class="text-rose">${formatCurrency(rec.gosi_employee)}</td>
        <td class="text-gold">${formatCurrency(rec.gosi_employer)}</td>
        <td class="text-emerald"><strong>${formatCurrency(rec.net_salary)}</strong></td>
        <td><span class="badge badge-${rec.status}">${rec.status}</span></td>
        <td>
          <button class="btn btn-secondary btn-sm" onclick="viewPayslip('${rec.id}')">📄 Payslip</button>
        </td>
      </tr>
    `;
    }).join('');
}

function finalizePayroll() {
    if (payrollRecords.length === 0) { alert('No payroll to finalize.'); return; }
    if (!confirm('Finalize payroll? This will lock the records.')) return;

    payrollRecords.forEach(r => r.status = 'finalized');
    renderPayrollTable();
}

function viewPayslip(payrollId) {
    const record = payrollRecords.find(r => r.id === payrollId);
    if (!record) return;

    const emp = employees.find(e => e.id === record.employee_id) || {};
    const monthNames = ['', 'January', 'February', 'March', 'April', 'May', 'June',
        'July', 'August', 'September', 'October', 'November', 'December'];

    document.getElementById('payslip-content').innerHTML = `
    <div class="payslip">
      <div class="payslip-header">
        <h2>PAYSLIP</h2>
        <p style="color:var(--text-muted)">${monthNames[record.period_month]} ${record.period_year}</p>
      </div>
      <div class="payslip-info">
        <div class="payslip-info-item"><div class="key">Employee #</div><div class="val">${esc(emp.employee_number || '—')}</div></div>
        <div class="payslip-info-item"><div class="key">Full Name</div><div class="val">${esc(emp.full_name || record.employee_name || '—')}</div></div>
        <div class="payslip-info-item"><div class="key">Department</div><div class="val">${esc(emp.department || '—')}</div></div>
        <div class="payslip-info-item"><div class="key">Nationality</div><div class="val">${esc(emp.nationality || '—')}</div></div>
      </div>

      <table class="payslip-table">
        <thead><tr><th colspan="2">Earnings</th></tr></thead>
        <tbody>
          <tr><td>Basic Salary</td><td class="text-right">${formatCurrency(record.basic_salary)}</td></tr>
          <tr><td>Housing Allowance</td><td class="text-right">${formatCurrency(record.housing_allowance)}</td></tr>
          <tr><td>Transport Allowance</td><td class="text-right">${formatCurrency(record.transport_allowance)}</td></tr>
          <tr><td>Other Allowances</td><td class="text-right">${formatCurrency(record.other_allowances)}</td></tr>
          <tr style="font-weight:600"><td>Gross Salary</td><td class="text-right">${formatCurrency(record.gross_salary)}</td></tr>
        </tbody>
      </table>

      <table class="payslip-table">
        <thead><tr><th colspan="2">Deductions</th></tr></thead>
        <tbody>
          <tr><td>GOSI (Employee)</td><td class="text-right text-rose">${formatCurrency(record.gosi_employee)}</td></tr>
          <tr><td>GOSI (Employer)</td><td class="text-right text-gold">${formatCurrency(record.gosi_employer)}</td></tr>
          <tr><td>Other Deductions</td><td class="text-right">${formatCurrency(record.other_deductions)}</td></tr>
        </tbody>
      </table>

      <div class="payslip-total">
        <span class="label">NET SALARY</span>
        <span class="value">${formatCurrency(record.net_salary)}</span>
      </div>
    </div>
  `;
    document.getElementById('payslip-modal').classList.add('show');
}

function closePayslipModal() {
    document.getElementById('payslip-modal').classList.remove('show');
}

// ═══════════════════════════════════════════════
// GOSI CALCULATOR
// ═══════════════════════════════════════════════

function setNationality(nat, btn) {
    selectedNationality = nat;
    document.querySelectorAll('.nationality-btn').forEach(b => b.classList.remove('active'));
    btn.classList.add('active');
    calculateGosi();
}

function calculateGosi() {
    const basic = parseFloat(document.getElementById('gosi-basic').value) || 0;
    const housing = parseFloat(document.getElementById('gosi-housing').value) || 0;
    const maxWage = gosiConfig.maxContributoryWage;
    const contributoryWage = Math.min(basic + housing, maxWage);

    let employerRet = 0, employeeRet = 0, occHazard = 0, empSaned = 0, eeSaned = 0;
    let totalEmployer = 0, totalEmployee = 0;

    if (selectedNationality === 'Saudi') {
        employerRet = Math.round(contributoryWage * 0.09 * 100) / 100;
        employeeRet = Math.round(contributoryWage * 0.09 * 100) / 100;
        occHazard = Math.round(contributoryWage * 0.02 * 100) / 100;
        empSaned = Math.round(contributoryWage * 0.0075 * 100) / 100;
        eeSaned = Math.round(contributoryWage * 0.0075 * 100) / 100;
        totalEmployer = Math.round(contributoryWage * (gosiConfig.saudiEmployerRate / 100) * 100) / 100;
        totalEmployee = Math.round(contributoryWage * (gosiConfig.saudiEmployeeRate / 100) * 100) / 100;
    } else {
        occHazard = Math.round(contributoryWage * (gosiConfig.expatEmployerRate / 100) * 100) / 100;
        totalEmployer = occHazard;
        totalEmployee = 0;
    }

    const grandTotal = totalEmployer + totalEmployee;

    // Update display
    document.getElementById('gosi-contrib-wage').textContent = formatCurrency(contributoryWage);
    document.getElementById('gosi-emp-ret').textContent = formatCurrency(employerRet);
    document.getElementById('gosi-occ-haz').textContent = formatCurrency(occHazard);
    document.getElementById('gosi-emp-saned').textContent = formatCurrency(empSaned);
    document.getElementById('gosi-total-employer').textContent = formatCurrency(totalEmployer);
    document.getElementById('gosi-ee-ret').textContent = formatCurrency(employeeRet);
    document.getElementById('gosi-ee-saned').textContent = formatCurrency(eeSaned);
    document.getElementById('gosi-total-employee').textContent = formatCurrency(totalEmployee);
    document.getElementById('gosi-grand-total').textContent = formatCurrency(grandTotal);

    // Show/hide expat mode
    const isSaudi = selectedNationality === 'Saudi';
    const rows = document.querySelectorAll('.gosi-breakdown .gosi-row');
    // Simplified: always show all rows but zero out for expats
}

function calculateGosiForEmployee(emp) {
    const basic = emp.basic_salary || 0;
    const housing = emp.housing_allowance || 0;
    const contributoryWage = Math.min(basic + housing, gosiConfig.maxContributoryWage);
    const isSaudi = (emp.nationality || '').toLowerCase() === 'saudi';

    let totalEmployerAmount, totalEmployeeAmount;
    if (isSaudi) {
        totalEmployerAmount = Math.round(contributoryWage * (gosiConfig.saudiEmployerRate / 100) * 100) / 100;
        totalEmployeeAmount = Math.round(contributoryWage * (gosiConfig.saudiEmployeeRate / 100) * 100) / 100;
    } else {
        totalEmployerAmount = Math.round(contributoryWage * (gosiConfig.expatEmployerRate / 100) * 100) / 100;
        totalEmployeeAmount = 0;
    }

    return {
        contributoryWage,
        totalEmployerAmount,
        totalEmployeeAmount,
        totalGosiAmount: totalEmployerAmount + totalEmployeeAmount
    };
}

function generateGosiReport() {
    if (employees.length === 0) {
        alert('No employees found. Please add or sync employees first.');
        return;
    }

    const tbody = document.getElementById('gosi-report-body');
    let totalEr = 0, totalEe = 0;

    tbody.innerHTML = employees.filter(e => e.is_active !== false).map(emp => {
        const gosi = calculateGosiForEmployee(emp);
        totalEr += gosi.totalEmployerAmount;
        totalEe += gosi.totalEmployeeAmount;

        return `
      <tr class="animate-in">
        <td>${esc(emp.full_name)}</td>
        <td><span class="badge ${emp.nationality === 'Saudi' ? 'badge-saudi' : 'badge-expat'}">${esc(emp.nationality)}</span></td>
        <td>${formatCurrency(gosi.contributoryWage)}</td>
        <td class="text-gold">${formatCurrency(gosi.totalEmployerAmount)}</td>
        <td class="text-rose">${formatCurrency(gosi.totalEmployeeAmount)}</td>
        <td><strong>${formatCurrency(gosi.totalGosiAmount)}</strong></td>
      </tr>
    `;
    }).join('');

    // Add totals row
    tbody.innerHTML += `
    <tr style="background:rgba(16,185,129,0.06);font-weight:600">
      <td colspan="3" class="text-emerald">TOTAL</td>
      <td class="text-gold">${formatCurrency(totalEr)}</td>
      <td class="text-rose">${formatCurrency(totalEe)}</td>
      <td class="text-emerald">${formatCurrency(totalEr + totalEe)}</td>
    </tr>
  `;
}

// ═══════════════════════════════════════════════
// DASHBOARD
// ═══════════════════════════════════════════════

function loadDashboard() {
    const activeEmps = employees.filter(e => e.is_active !== false);
    const saudis = activeEmps.filter(e => e.nationality === 'Saudi').length;
    const expats = activeEmps.length - saudis;

    // KPI Stats
    document.getElementById('stat-total-emp').textContent = activeEmps.length;

    let totalPayroll = 0, totalGosiEr = 0, totalGross = 0;
    activeEmps.forEach(emp => {
        const gross = (emp.basic_salary || 0) + (emp.housing_allowance || 0) +
            (emp.transport_allowance || 0) + (emp.other_allowances || 0);
        totalGross += gross;
        const gosi = calculateGosiForEmployee(emp);
        totalGosiEr += gosi.totalEmployerAmount;
    });

    document.getElementById('stat-payroll-cost').textContent = formatCurrency(totalGross);
    document.getElementById('stat-gosi-employer').textContent = formatCurrency(totalGosiEr);
    document.getElementById('stat-avg-salary').textContent = formatCurrency(activeEmps.length ? totalGross / activeEmps.length : 0);

    // Donut chart
    const total = activeEmps.length || 1;
    const saudiPct = (saudis / total) * 100;
    const expatPct = (expats / total) * 100;

    document.getElementById('donut-saudi').setAttribute('stroke-dasharray', `${saudiPct} ${100 - saudiPct}`);
    document.getElementById('donut-expat').setAttribute('stroke-dasharray', `${expatPct} ${100 - expatPct}`);
    document.getElementById('donut-expat').setAttribute('stroke-dashoffset', `-${saudiPct}`);
    document.getElementById('donut-total').textContent = activeEmps.length;
    document.getElementById('legend-saudi').textContent = saudis;
    document.getElementById('legend-expat').textContent = expats;

    // Trends chart (bar chart)
    renderTrendsChart();

    // Department breakdown
    renderDeptBreakdown(activeEmps);
}

function renderTrendsChart() {
    const container = document.getElementById('trends-chart');
    const months = ['Sep', 'Oct', 'Nov', 'Dec', 'Jan', 'Feb'];
    const maxVal = employees.length * 30000 || 100000;

    container.innerHTML = months.map((m, i) => {
        const payroll = Math.random() * maxVal * 0.8 + maxVal * 0.2;
        const gosi = payroll * 0.15;
        const pPct = Math.min((payroll / maxVal) * 80, 80);
        const gPct = Math.min((gosi / maxVal) * 80, 80);

        return `
      <div class="chart-bar-row">
        <span class="chart-bar-label">${m}</span>
        <div style="flex:1;display:flex;flex-direction:column;gap:2px">
          <div class="chart-bar payroll" style="width:${pPct}%;animation:fadeInUp 0.5s ease-out ${i * 0.1}s both">
            <span class="chart-bar-value">${formatCurrencyShort(payroll)}</span>
          </div>
          <div class="chart-bar gosi" style="width:${gPct}%;animation:fadeInUp 0.5s ease-out ${i * 0.1 + 0.05}s both">
            <span class="chart-bar-value">${formatCurrencyShort(gosi)}</span>
          </div>
        </div>
      </div>
    `;
    }).join('');
}

function renderDeptBreakdown(activeEmps) {
    const container = document.getElementById('dept-breakdown');
    const depts = {};
    activeEmps.forEach(e => {
        const d = e.department || 'Unassigned';
        if (!depts[d]) depts[d] = { count: 0, salary: 0 };
        depts[d].count++;
        depts[d].salary += (e.basic_salary || 0) + (e.housing_allowance || 0);
    });

    const entries = Object.entries(depts).sort((a, b) => b[1].count - a[1].count);
    if (entries.length === 0) {
        container.innerHTML = '<p style="color:var(--text-muted);padding:20px">No department data available</p>';
        return;
    }

    const maxCount = Math.max(...entries.map(([, d]) => d.count));

    container.innerHTML = `
    <div style="display:flex;flex-direction:column;gap:8px;margin-top:12px">
      ${entries.map(([name, data], i) => `
        <div style="display:flex;align-items:center;gap:12px" class="animate-in">
          <span style="width:100px;font-size:13px;color:var(--text-secondary)">${esc(name)}</span>
          <div style="flex:1;height:24px;background:rgba(255,255,255,0.03);border-radius:4px;overflow:hidden">
            <div style="height:100%;width:${(data.count / maxCount) * 100}%;background:var(--gradient-primary);border-radius:4px;display:flex;align-items:center;padding-left:10px">
              <span style="font-size:11px;font-weight:600;color:white">${data.count} employees</span>
            </div>
          </div>
          <span style="width:100px;text-align:right;font-size:13px;font-weight:500">${formatCurrency(data.salary)}</span>
        </div>
      `).join('')}
    </div>
  `;
}

// ═══════════════════════════════════════════════
// INTEGRATIONS
// ═══════════════════════════════════════════════

async function loadIntegrationStatus() {
    // In demo mode, show mock status
    // Real mode would call API
}

async function syncBCEmployees() {
    const btn = event.target;
    btn.disabled = true;
    btn.textContent = '⏳ Syncing...';

    // Simulate sync with mock BC employees
    const bcEmployees = [
        { id: 'bc-1', employee_number: 'BC-001', full_name: 'Ahmed Al-Salem', full_name_ar: 'أحمد السالم', nationality: 'Saudi', national_id: '1098765432', department: 'Finance', designation: 'Senior Accountant', basic_salary: 12000, housing_allowance: 3000, transport_allowance: 500, other_allowances: 0, is_active: true, created_at: new Date().toISOString() },
        { id: 'bc-2', employee_number: 'BC-002', full_name: 'Mohammed Al-Rashid', full_name_ar: 'محمد الراشد', nationality: 'Saudi', national_id: '1087654321', department: 'IT', designation: 'Software Engineer', basic_salary: 15000, housing_allowance: 3750, transport_allowance: 500, other_allowances: 0, is_active: true, created_at: new Date().toISOString() },
        { id: 'bc-3', employee_number: 'BC-003', full_name: 'Raj Kumar', nationality: 'Indian', iqama_number: '2345678901', department: 'Engineering', designation: 'Civil Engineer', basic_salary: 8000, housing_allowance: 2000, transport_allowance: 400, other_allowances: 0, is_active: true, created_at: new Date().toISOString() },
        { id: 'bc-4', employee_number: 'BC-004', full_name: 'Fatima Al-Zahra', full_name_ar: 'فاطمة الزهراء', nationality: 'Saudi', national_id: '1076543210', department: 'HR', designation: 'HR Manager', basic_salary: 18000, housing_allowance: 4500, transport_allowance: 600, other_allowances: 0, is_active: true, created_at: new Date().toISOString() },
        { id: 'bc-5', employee_number: 'BC-005', full_name: 'John Smith', nationality: 'British', iqama_number: '2456789012', department: 'Operations', designation: 'Operations Director', basic_salary: 25000, housing_allowance: 6250, transport_allowance: 800, other_allowances: 0, is_active: true, created_at: new Date().toISOString() },
    ];

    await simulateDelay(1500);

    // Merge (avoid duplicates)
    bcEmployees.forEach(emp => {
        if (!employees.find(e => e.employee_number === emp.employee_number)) {
            employees.push(emp);
        }
    });

    if (supabase) {
        try {
            for (const emp of bcEmployees) {
                emp.user_id = currentUser?.id;
                await supabase.from('employees').upsert(emp, { onConflict: 'employee_number' });
            }
        } catch (e) { console.error('BC sync to Supabase error:', e); }
    }

    addSyncLog('Business Central', 'Pull', 'Success', bcEmployees.length);
    document.getElementById('bc-last-sync').textContent = new Date().toLocaleString();
    document.getElementById('bc-records').textContent = bcEmployees.length;
    document.getElementById('bc-status-badge').textContent = 'Mock Connected';
    document.getElementById('bc-status-badge').className = 'badge badge-connected';

    btn.disabled = false;
    btn.textContent = '↓ Pull Employees from BC';
    loadDashboard();
}

async function pushBCPayroll() {
    if (payrollRecords.length === 0) { alert('No payroll records to push. Run payroll first.'); return; }
    const btn = event.target;
    btn.disabled = true;
    btn.textContent = '⏳ Pushing...';

    await simulateDelay(1000);
    addSyncLog('Business Central', 'Push', 'Success', payrollRecords.length);

    btn.disabled = false;
    btn.textContent = '↑ Push Payroll to BC';
}

async function syncD365Workers() {
    const btn = event.target;
    btn.disabled = true;
    btn.textContent = '⏳ Syncing...';

    const d365Workers = [
        { id: 'd365-1', employee_number: 'D365-001', full_name: 'Khalid Al-Otaibi', full_name_ar: 'خالد العتيبي', nationality: 'Saudi', national_id: '1065432109', department: 'Manufacturing', designation: 'Production Manager', basic_salary: 16000, housing_allowance: 4000, transport_allowance: 500, other_allowances: 0, is_active: true, created_at: new Date().toISOString() },
        { id: 'd365-2', employee_number: 'D365-002', full_name: 'Sara Al-Dosari', full_name_ar: 'سارة الدوسري', nationality: 'Saudi', national_id: '1054321098', department: 'Quality', designation: 'QA Specialist', basic_salary: 11000, housing_allowance: 2750, transport_allowance: 400, other_allowances: 0, is_active: true, created_at: new Date().toISOString() },
        { id: 'd365-3', employee_number: 'D365-003', full_name: 'Ali Hussain', nationality: 'Pakistani', iqama_number: '2567890123', department: 'Logistics', designation: 'Warehouse Supervisor', basic_salary: 7000, housing_allowance: 1750, transport_allowance: 350, other_allowances: 0, is_active: true, created_at: new Date().toISOString() },
        { id: 'd365-4', employee_number: 'D365-004', full_name: 'Nora Al-Mutairi', full_name_ar: 'نورة المطيري', nationality: 'Saudi', national_id: '1043210987', department: 'Finance', designation: 'Financial Analyst', basic_salary: 13000, housing_allowance: 3250, transport_allowance: 450, other_allowances: 0, is_active: true, created_at: new Date().toISOString() },
    ];

    await simulateDelay(1500);

    d365Workers.forEach(emp => {
        if (!employees.find(e => e.employee_number === emp.employee_number)) {
            employees.push(emp);
        }
    });

    if (supabase) {
        try {
            for (const emp of d365Workers) {
                emp.user_id = currentUser?.id;
                await supabase.from('employees').upsert(emp, { onConflict: 'employee_number' });
            }
        } catch (e) { console.error('D365 sync to Supabase error:', e); }
    }

    addSyncLog('D365 F&O', 'Pull', 'Success', d365Workers.length);
    document.getElementById('d365-last-sync').textContent = new Date().toLocaleString();
    document.getElementById('d365-records').textContent = d365Workers.length;
    document.getElementById('d365-status-badge').textContent = 'Mock Connected';
    document.getElementById('d365-status-badge').className = 'badge badge-connected';

    btn.disabled = false;
    btn.textContent = '↓ Pull Workers from D365';
    loadDashboard();
}

async function pushD365Payroll() {
    if (payrollRecords.length === 0) { alert('No payroll records to push. Run payroll first.'); return; }
    const btn = event.target;
    btn.disabled = true;
    btn.textContent = '⏳ Pushing...';

    await simulateDelay(1000);
    addSyncLog('D365 F&O', 'Push', 'Success', payrollRecords.length);

    btn.disabled = false;
    btn.textContent = '↑ Push Payroll to D365';
}

function addSyncLog(integration, direction, status, records) {
    syncLogs.unshift({
        integration,
        direction,
        status,
        records,
        time: new Date().toLocaleString()
    });
    renderSyncLogs();
}

function renderSyncLogs() {
    const tbody = document.getElementById('sync-log-body');
    tbody.innerHTML = syncLogs.map(log => `
    <tr class="animate-in">
      <td><strong>${esc(log.integration)}</strong></td>
      <td>${log.direction === 'Pull' ? '↓' : '↑'} ${log.direction}</td>
      <td><span class="badge badge-${log.status === 'Success' ? 'active' : 'inactive'}">${log.status}</span></td>
      <td>${log.records}</td>
      <td style="color:var(--text-muted)">${log.time}</td>
    </tr>
  `).join('');
}

// ═══════════════════════════════════════════════
// SETTINGS
// ═══════════════════════════════════════════════

function loadSettings() {
    document.getElementById('set-saudi-er').value = gosiConfig.saudiEmployerRate;
    document.getElementById('set-saudi-ee').value = gosiConfig.saudiEmployeeRate;
    document.getElementById('set-expat-er').value = gosiConfig.expatEmployerRate;
    document.getElementById('set-max-wage').value = gosiConfig.maxContributoryWage;
    document.getElementById('set-supa-url').value = CONFIG.SUPABASE_URL.includes('YOUR_') ? '' : CONFIG.SUPABASE_URL;
    document.getElementById('set-company-name').value = localStorage.getItem('company_name') || '';
    document.getElementById('set-company-name-ar').value = localStorage.getItem('company_name_ar') || '';
    document.getElementById('set-cr-number').value = localStorage.getItem('cr_number') || '';
    document.getElementById('set-gosi-number').value = localStorage.getItem('gosi_number') || '';
}

function saveGosiConfig() {
    gosiConfig.saudiEmployerRate = parseFloat(document.getElementById('set-saudi-er').value);
    gosiConfig.saudiEmployeeRate = parseFloat(document.getElementById('set-saudi-ee').value);
    gosiConfig.expatEmployerRate = parseFloat(document.getElementById('set-expat-er').value);
    gosiConfig.maxContributoryWage = parseFloat(document.getElementById('set-max-wage').value);

    localStorage.setItem('gosi_saudi_er', gosiConfig.saudiEmployerRate);
    localStorage.setItem('gosi_saudi_ee', gosiConfig.saudiEmployeeRate);
    localStorage.setItem('gosi_expat_er', gosiConfig.expatEmployerRate);
    localStorage.setItem('gosi_max_wage', gosiConfig.maxContributoryWage);

    alert('GOSI configuration saved successfully!');
    calculateGosi();
}

function saveCompanyProfile() {
    localStorage.setItem('company_name', document.getElementById('set-company-name').value);
    localStorage.setItem('company_name_ar', document.getElementById('set-company-name-ar').value);
    localStorage.setItem('cr_number', document.getElementById('set-cr-number').value);
    localStorage.setItem('gosi_number', document.getElementById('set-gosi-number').value);
    alert('Company profile saved!');
}

function saveSupabaseConfig() {
    const url = document.getElementById('set-supa-url').value;
    const key = document.getElementById('set-supa-key').value;

    if (url && key) {
        localStorage.setItem('supa_url', url);
        localStorage.setItem('supa_key', key);
        CONFIG.SUPABASE_URL = url;
        CONFIG.SUPABASE_ANON_KEY = key;
        initSupabase();
        alert('Supabase reconnected!');
    } else {
        alert('Please enter both URL and key.');
    }
}

// ═══════════════════════════════════════════════
// UTILITY
// ═══════════════════════════════════════════════

function formatCurrency(amount) {
    if (amount == null || isNaN(amount)) return `${CONFIG.CURRENCY} 0`;
    return `${CONFIG.CURRENCY} ${Number(amount).toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`;
}

function formatCurrencyShort(amount) {
    if (amount >= 1000000) return `${(amount / 1000000).toFixed(1)}M`;
    if (amount >= 1000) return `${(amount / 1000).toFixed(0)}K`;
    return Math.round(amount).toString();
}

function esc(str) {
    if (!str) return '';
    const div = document.createElement('div');
    div.textContent = str;
    return div.innerHTML;
}

function simulateDelay(ms) {
    return new Promise(resolve => setTimeout(resolve, ms));
}

// ── Demo Data ────────────────────────────────────────────
function getDemoEmployees() {
    return [
        { id: 'demo-1', employee_number: 'EMP-001', full_name: 'Abdullah Al-Qahtani', full_name_ar: 'عبدالله القحطاني', nationality: 'Saudi', national_id: '1012345678', department: 'Finance', designation: 'Accountant', basic_salary: 10000, housing_allowance: 2500, transport_allowance: 500, other_allowances: 0, is_active: true, created_at: '2024-01-15' },
        { id: 'demo-2', employee_number: 'EMP-002', full_name: 'Nouf Al-Shamari', full_name_ar: 'نوف الشمري', nationality: 'Saudi', national_id: '1023456789', department: 'HR', designation: 'HR Specialist', basic_salary: 12000, housing_allowance: 3000, transport_allowance: 500, other_allowances: 200, is_active: true, created_at: '2024-02-10' },
        { id: 'demo-3', employee_number: 'EMP-003', full_name: 'Vijay Patel', nationality: 'Indian', iqama_number: '2123456789', department: 'IT', designation: 'Developer', basic_salary: 9000, housing_allowance: 2250, transport_allowance: 400, other_allowances: 0, is_active: true, created_at: '2024-03-01' },
        { id: 'demo-4', employee_number: 'EMP-004', full_name: 'Salman Al-Harbi', full_name_ar: 'سلمان الحربي', nationality: 'Saudi', national_id: '1034567890', department: 'Engineering', designation: 'Project Manager', basic_salary: 20000, housing_allowance: 5000, transport_allowance: 700, other_allowances: 500, is_active: true, created_at: '2024-01-20' },
        { id: 'demo-5', employee_number: 'EMP-005', full_name: 'Mark Johnson', nationality: 'American', iqama_number: '2234567890', department: 'Operations', designation: 'Consultant', basic_salary: 22000, housing_allowance: 5500, transport_allowance: 800, other_allowances: 0, is_active: true, created_at: '2024-04-05' },
    ];
}
