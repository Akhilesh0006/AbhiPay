// Dashboard functionality
let currentUser = null;

document.addEventListener('DOMContentLoaded', function() {
    initializeDashboard();
    setupEventListeners();
});

function initializeDashboard() {
    // Load user profile and dashboard data
    loadUserProfile();
    loadTransactions();
    loadWalletBalance();
    loadNotifications();
}

function setupEventListeners() {
    // Send money form
    document.getElementById('send-money-form').addEventListener('submit', handleSendMoney);
    
    // KYC form
    document.getElementById('kyc-form').addEventListener('submit', handleKYCSubmission);
    
    // Wallet forms
    document.getElementById('add-money-form').addEventListener('submit', handleAddMoney);
    document.getElementById('withdraw-money-form').addEventListener('submit', handleWithdrawMoney);
    
    // Input formatting
    document.getElementById('aadhar-number').addEventListener('input', formatAadhar);
    document.getElementById('pan-number').addEventListener('input', formatPAN);
    document.getElementById('recipient-mobile').addEventListener('input', formatMobile);
}

function showSection(sectionName) {
    // Hide all sections
    const sections = document.querySelectorAll('.content-section');
    sections.forEach(section => section.style.display = 'none');
    
    // Show selected section
    document.getElementById(sectionName + '-section').style.display = 'block';
    
    // Update navigation
    const navLinks = document.querySelectorAll('.nav-link');
    navLinks.forEach(link => link.classList.remove('active'));
    event.target.classList.add('active');
}

async function loadUserProfile() {
    try {
        const response = await fetch('/api/UserProfile/profile', {
            method: 'GET',
            headers: {
                'Authorization': 'Bearer ' + getAuthToken(),
                'Content-Type': 'application/json'
            }
        });
        
        if (response.ok) {
            const profile = await response.json();
            currentUser = profile;
            displayProfile(profile);
            updateKYCStatus(profile.kycStatus);
        } else if (response.status === 404) {
            // Profile not found, show create profile form
            showCreateProfileForm();
        }
    } catch (error) {
        console.error('Error loading profile:', error);
        showNotification('Error loading profile', 'error');
    }
}

function displayProfile(profile) {
    document.getElementById('profile-mobile').value = profile.mobileNumber || '';
    document.getElementById('profile-name').value = profile.fullName || '';
    document.getElementById('profile-dob').value = profile.dateOfBirth || '';
    document.getElementById('profile-address').value = profile.address || '';
    
    // Display bank accounts
    const bankAccountsDiv = document.getElementById('bank-accounts');
    if (profile.bankAccounts && profile.bankAccounts.length > 0) {
        bankAccountsDiv.innerHTML = profile.bankAccounts.map(account => `
            <div class="card mb-2">
                <div class="card-body">
                    <h6 class="card-title">${account.bankName}</h6>
                    <p class="card-text">
                        Account: ****${account.accountNumber.slice(-4)}<br>
                        IFSC: ${account.ifsc}<br>
                        ${account.isPrimary ? '<span class="badge bg-primary">Primary</span>' : ''}
                        ${account.isVerified ? '<span class="badge bg-success">Verified</span>' : '<span class="badge bg-warning">Pending</span>'}
                    </p>
                </div>
            </div>
        `).join('');
    } else {
        bankAccountsDiv.innerHTML = '<p class="text-muted">No bank accounts added yet.</p>';
    }
}

function updateKYCStatus(status) {
    const kycStatusElement = document.getElementById('kyc-status');
    const kycAlert = document.getElementById('kyc-alert');
    
    kycStatusElement.textContent = status;
    
    if (status === 'Verified') {
        kycStatusElement.className = 'card-text text-success';
        kycAlert.style.display = 'none';
    } else if (status === 'Rejected') {
        kycStatusElement.className = 'card-text text-danger';
        kycAlert.style.display = 'block';
    } else {
        kycStatusElement.className = 'card-text text-warning';
        kycAlert.style.display = 'block';
    }
}

async function loadTransactions() {
    try {
        const response = await fetch('/api/Payment/transactions', {
            method: 'GET',
            headers: {
                'Authorization': 'Bearer ' + getAuthToken(),
                'Content-Type': 'application/json'
            }
        });
        
        if (response.ok) {
            const transactions = await response.json();
            displayTransactions(transactions);
        }
    } catch (error) {
        console.error('Error loading transactions:', error);
    }
}

function displayTransactions(transactions) {
    const tbody = document.getElementById('transactions-table');
    
    if (transactions.length === 0) {
        tbody.innerHTML = '<tr><td colspan="5" class="text-center text-muted">No transactions found</td></tr>';
        return;
    }
    
    tbody.innerHTML = transactions.map(transaction => `
        <tr>
            <td>${transaction.transactionId}</td>
            <td>${transaction.recipientName || transaction.recipientMobile}</td>
            <td>₹${transaction.amount.toFixed(2)}</td>
            <td><span class="badge bg-${getStatusColor(transaction.status)}">${transaction.status}</span></td>
            <td>${new Date(transaction.createdAt).toLocaleDateString()}</td>
        </tr>
    `).join('');
}

function getStatusColor(status) {
    switch (status.toLowerCase()) {
        case 'completed': return 'success';
        case 'pending': return 'warning';
        case 'failed': return 'danger';
        case 'processing': return 'info';
        default: return 'secondary';
    }
}

async function handleSendMoney(event) {
    event.preventDefault();
    
    const formData = {
        recipientMobile: document.getElementById('recipient-mobile').value,
        recipientName: document.getElementById('recipient-name').value,
        amount: parseFloat(document.getElementById('amount').value),
        description: document.getElementById('description').value
    };
    
    try {
        const response = await fetch('/api/Payment/send-money', {
            method: 'POST',
            headers: {
                'Authorization': 'Bearer ' + getAuthToken(),
                'Content-Type': 'application/json'
            },
            body: JSON.stringify(formData)
        });
        
        const result = await response.json();
        
        if (response.ok) {
            showNotification(`Money sent successfully! Transaction ID: ${result.transactionId}`, 'success');
            document.getElementById('send-money-form').reset();
            loadTransactions(); // Refresh transactions
        } else {
            showNotification(result.message || 'Failed to send money', 'error');
        }
    } catch (error) {
        console.error('Error sending money:', error);
        showNotification('Error sending money', 'error');
    }
}

async function handleKYCSubmission(event) {
    event.preventDefault();
    
    const formData = {
        aadharNumber: document.getElementById('aadhar-number').value,
        panNumber: document.getElementById('pan-number').value
    };
    
    try {
        const response = await fetch('/api/UserProfile/submit-kyc', {
            method: 'POST',
            headers: {
                'Authorization': 'Bearer ' + getAuthToken(),
                'Content-Type': 'application/json'
            },
            body: JSON.stringify(formData)
        });
        
        const result = await response.json();
        
        if (response.ok) {
            showNotification('KYC submitted successfully. Verification in progress.', 'success');
            document.getElementById('kyc-form').reset();
            loadUserProfile(); // Refresh profile
        } else {
            showNotification(result.message || 'Failed to submit KYC', 'error');
        }
    } catch (error) {
        console.error('Error submitting KYC:', error);
        showNotification('Error submitting KYC', 'error');
    }
}

function formatAadhar(event) {
    let value = event.target.value.replace(/\D/g, '');
    if (value.length > 12) value = value.slice(0, 12);
    event.target.value = value;
}

function formatPAN(event) {
    let value = event.target.value.toUpperCase().replace(/[^A-Z0-9]/g, '');
    if (value.length > 10) value = value.slice(0, 10);
    event.target.value = value;
}

function formatMobile(event) {
    let value = event.target.value.replace(/\D/g, '');
    if (value.length > 10) value = value.slice(0, 10);
    event.target.value = value;
}

function showNotification(message, type = 'info') {
    const toast = document.getElementById('notification-toast');
    const toastMessage = document.getElementById('toast-message');
    
    toastMessage.textContent = message;
    toast.className = `toast show bg-${type === 'error' ? 'danger' : type === 'success' ? 'success' : 'info'} text-white`;
    
    // Auto hide after 5 seconds
    setTimeout(() => {
        toast.classList.remove('show');
    }, 5000);
}

function showVoiceAlert(message) {
    const modal = new bootstrap.Modal(document.getElementById('voiceAlertModal'));
    document.getElementById('voice-alert-message').textContent = message;
    modal.show();
    
    // In a real implementation, you would play an audio file here
    // For demo purposes, we'll just show the modal
}

function getAuthToken() {
    // In a real implementation, this would get the JWT token from localStorage or cookies
    // For demo purposes, we'll return a placeholder
    return localStorage.getItem('authToken') || 'demo-token';
}

function showCreateProfileForm() {
    // This would show a form to create the initial profile
    showNotification('Please complete your profile setup first', 'warning');
    showSection('profile');
}

// Wallet Management Functions
async function loadWalletBalance() {
    try {
        const response = await fetch('/api/Wallet/balance', {
            method: 'GET',
            headers: {
                'Authorization': 'Bearer ' + getAuthToken(),
                'Content-Type': 'application/json'
            }
        });
        
        if (response.ok) {
            const wallet = await response.json();
            displayWalletBalance(wallet);
            updateWalletLimits(wallet);
        }
    } catch (error) {
        console.error('Error loading wallet balance:', error);
    }
}

function displayWalletBalance(wallet) {
    document.getElementById('wallet-balance').textContent = wallet.balance.toFixed(2);
}

function updateWalletLimits(wallet) {
    // Update daily limits
    const dailyProgress = (wallet.dailyUsed / wallet.dailyLimit) * 100;
    document.getElementById('daily-progress').style.width = dailyProgress + '%';
    document.getElementById('daily-used').textContent = wallet.dailyUsed.toFixed(2);
    document.getElementById('daily-limit').textContent = wallet.dailyLimit.toFixed(2);
    
    // Update monthly limits
    const monthlyProgress = (wallet.monthlyUsed / wallet.monthlyLimit) * 100;
    document.getElementById('monthly-progress').style.width = monthlyProgress + '%';
    document.getElementById('monthly-used').textContent = wallet.monthlyUsed.toFixed(2);
    document.getElementById('monthly-limit').textContent = wallet.monthlyLimit.toFixed(2);
    
    // Update progress bar colors
    const dailyProgressBar = document.getElementById('daily-progress');
    const monthlyProgressBar = document.getElementById('monthly-progress');
    
    dailyProgressBar.className = `progress-bar ${dailyProgress > 80 ? 'bg-danger' : dailyProgress > 60 ? 'bg-warning' : 'bg-success'}`;
    monthlyProgressBar.className = `progress-bar ${monthlyProgress > 80 ? 'bg-danger' : monthlyProgress > 60 ? 'bg-warning' : 'bg-success'}`;
}

async function handleAddMoney(event) {
    event.preventDefault();
    
    const amount = parseFloat(document.getElementById('add-amount').value);
    
    try {
        const response = await fetch('/api/Wallet/add-money', {
            method: 'POST',
            headers: {
                'Authorization': 'Bearer ' + getAuthToken(),
                'Content-Type': 'application/json'
            },
            body: JSON.stringify({ amount })
        });
        
        const result = await response.json();
        
        if (response.ok) {
            showNotification(`₹${amount} added to wallet successfully!`, 'success');
            document.getElementById('add-money-form').reset();
            loadWalletBalance();
        } else {
            showNotification(result.message || 'Failed to add money', 'error');
        }
    } catch (error) {
        console.error('Error adding money:', error);
        showNotification('Error adding money', 'error');
    }
}

async function handleWithdrawMoney(event) {
    event.preventDefault();
    
    const amount = parseFloat(document.getElementById('withdraw-amount').value);
    const bankAccountId = parseInt(document.getElementById('withdraw-bank').value);
    
    try {
        const response = await fetch('/api/Wallet/withdraw', {
            method: 'POST',
            headers: {
                'Authorization': 'Bearer ' + getAuthToken(),
                'Content-Type': 'application/json'
            },
            body: JSON.stringify({ amount, bankAccountId })
        });
        
        const result = await response.json();
        
        if (response.ok) {
            showNotification(`₹${amount} withdrawn successfully!`, 'success');
            document.getElementById('withdraw-money-form').reset();
            loadWalletBalance();
        } else {
            showNotification(result.message || 'Failed to withdraw money', 'error');
        }
    } catch (error) {
        console.error('Error withdrawing money:', error);
        showNotification('Error withdrawing money', 'error');
    }
}

// Load bank accounts for withdrawal dropdown
async function loadBankAccounts() {
    if (!currentUser || !currentUser.bankAccounts) return;
    
    const select = document.getElementById('withdraw-bank');
    select.innerHTML = '<option value="">Select Bank Account</option>';
    
    currentUser.bankAccounts
        .filter(account => account.isVerified)
        .forEach(account => {
            const option = document.createElement('option');
            option.value = account.id;
            option.textContent = `${account.bankName} - ****${account.accountNumber.slice(-4)}`;
            select.appendChild(option);
        });
}

// Notification Functions
async function loadNotifications() {
    try {
        const response = await fetch('/api/Notification', {
            method: 'GET',
            headers: {
                'Authorization': 'Bearer ' + getAuthToken(),
                'Content-Type': 'application/json'
            }
        });
        
        if (response.ok) {
            const data = await response.json();
            displayNotifications(data.notifications);
            updateNotificationBadge(data.unreadCount);
        }
    } catch (error) {
        console.error('Error loading notifications:', error);
    }
}

function displayNotifications(notifications) {
    const container = document.getElementById('notifications-list');
    const loading = document.getElementById('notifications-loading');
    const empty = document.getElementById('notifications-empty');
    
    loading.style.display = 'none';
    
    if (notifications.length === 0) {
        empty.style.display = 'block';
        container.innerHTML = '';
        return;
    }
    
    empty.style.display = 'none';
    container.innerHTML = notifications.map(notification => `
        <div class="notification-item border-bottom p-3 ${!notification.isRead ? 'bg-light' : ''}" onclick="markAsRead(${notification.id})">
            <div class="d-flex justify-content-between align-items-start">
                <div class="flex-grow-1">
                    <h6 class="mb-1">${notification.title}</h6>
                    <p class="mb-1 text-muted">${notification.message}</p>
                    <small class="text-muted">${new Date(notification.createdAt).toLocaleString()}</small>
                </div>
                <div>
                    ${!notification.isRead ? '<span class="badge bg-primary">New</span>' : ''}
                    <span class="badge bg-secondary">${notification.type}</span>
                </div>
            </div>
        </div>
    `).join('');
}

function updateNotificationBadge(count) {
    const badge = document.getElementById('notification-badge');
    if (count > 0) {
        badge.textContent = count;
        badge.style.display = 'inline';
    } else {
        badge.style.display = 'none';
    }
}

async function markAsRead(notificationId) {
    try {
        const response = await fetch(`/api/Notification/${notificationId}/mark-read`, {
            method: 'POST',
            headers: {
                'Authorization': 'Bearer ' + getAuthToken(),
                'Content-Type': 'application/json'
            }
        });
        
        if (response.ok) {
            loadNotifications(); // Refresh notifications
        }
    } catch (error) {
        console.error('Error marking notification as read:', error);
    }
}

async function markAllAsRead() {
    try {
        const response = await fetch('/api/Notification/mark-all-read', {
            method: 'POST',
            headers: {
                'Authorization': 'Bearer ' + getAuthToken(),
                'Content-Type': 'application/json'
            }
        });
        
        if (response.ok) {
            showNotification('All notifications marked as read', 'success');
            loadNotifications(); // Refresh notifications
        }
    } catch (error) {
        console.error('Error marking all notifications as read:', error);
    }
}

// Enhanced showSection function to load data when switching sections
function showSection(sectionName) {
    // Hide all sections
    const sections = document.querySelectorAll('.content-section');
    sections.forEach(section => section.style.display = 'none');
    
    // Show selected section
    document.getElementById(sectionName + '-section').style.display = 'block';
    
    // Update navigation
    const navLinks = document.querySelectorAll('.nav-link');
    navLinks.forEach(link => link.classList.remove('active'));
    event.target.classList.add('active');
    
    // Load section-specific data
    switch (sectionName) {
        case 'wallet':
            loadWalletBalance();
            loadBankAccounts();
            break;
        case 'notifications':
            loadNotifications();
            break;
        case 'transactions':
            loadTransactions();
            break;
        case 'profile':
            loadUserProfile();
            break;
    }
}
