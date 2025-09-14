// SignalR connection for real-time notifications
let connection = null;

document.addEventListener('DOMContentLoaded', function() {
    initializeSignalR();
});

function initializeSignalR() {
    // Initialize SignalR connection
    connection = new signalR.HubConnectionBuilder()
        .withUrl("/notificationHub")
        .build();

    // Start connection
    connection.start().then(function () {
        console.log("SignalR connection established");
        
        // Join user group
        const userId = getCurrentUserId();
        if (userId) {
            connection.invoke("JoinGroup", `user_${userId}`);
        }
    }).catch(function (err) {
        console.error("SignalR connection error:", err);
    });

    // Handle connection events
    connection.onclose(function (err) {
        console.log("SignalR connection closed");
        // Attempt to reconnect after 5 seconds
        setTimeout(function() {
            connection.start();
        }, 5000);
    });

    // Register notification handlers
    connection.on("ReceiveNotification", function (notification) {
        handleNotification(notification);
    });

    connection.on("ReceivePopup", function (popup) {
        handlePopup(popup);
    });
}

function handleNotification(notification) {
    console.log("Received notification:", notification);
    
    switch (notification.type) {
        case 'transaction':
            handleTransactionNotification(notification);
            break;
        case 'kyc':
            handleKYCNotification(notification);
            break;
        default:
            showNotification(notification.message, 'info');
    }
}

function handleTransactionNotification(notification) {
    // Show notification
    showNotification(notification.message, notification.status === 'Completed' ? 'success' : 'warning');
    
    // Show voice alert for important transactions
    if (notification.status === 'Completed' || notification.status === 'Failed') {
        showVoiceAlert(notification.message);
    }
    
    // Refresh transactions list
    if (typeof loadTransactions === 'function') {
        loadTransactions();
    }
    
    // Update wallet balance if available
    if (typeof updateWalletBalance === 'function') {
        updateWalletBalance();
    }
}

function handleKYCNotification(notification) {
    // Show notification
    showNotification(notification.message, notification.status === 'Verified' ? 'success' : 'warning');
    
    // Update KYC status in UI
    if (typeof updateKYCStatus === 'function') {
        updateKYCStatus(notification.status);
    }
    
    // Refresh profile if available
    if (typeof loadUserProfile === 'function') {
        loadUserProfile();
    }
}

function handlePopup(popup) {
    // Show popup notification
    showNotification(popup.message, 'info');
    
    // You can also show a modal or custom popup here
    if (popup.title) {
        showCustomPopup(popup.title, popup.message);
    }
}

function showCustomPopup(title, message) {
    // Create a custom popup modal
    const modalHtml = `
        <div class="modal fade" id="customPopupModal" tabindex="-1" aria-hidden="true">
            <div class="modal-dialog">
                <div class="modal-content">
                    <div class="modal-header">
                        <h5 class="modal-title">${title}</h5>
                        <button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="Close"></button>
                    </div>
                    <div class="modal-body">
                        <p>${message}</p>
                    </div>
                    <div class="modal-footer">
                        <button type="button" class="btn btn-primary" data-bs-dismiss="modal">OK</button>
                    </div>
                </div>
            </div>
        </div>
    `;
    
    // Remove existing modal if any
    const existingModal = document.getElementById('customPopupModal');
    if (existingModal) {
        existingModal.remove();
    }
    
    // Add new modal to body
    document.body.insertAdjacentHTML('beforeend', modalHtml);
    
    // Show modal
    const modal = new bootstrap.Modal(document.getElementById('customPopupModal'));
    modal.show();
    
    // Remove modal after it's hidden
    document.getElementById('customPopupModal').addEventListener('hidden.bs.modal', function() {
        this.remove();
    });
}

function getCurrentUserId() {
    // In a real implementation, this would get the current user ID from authentication
    // For demo purposes, we'll return a placeholder
    return localStorage.getItem('userId') || 'demo-user';
}

// Voice alert functionality
function playVoiceAlert(message) {
    // In a real implementation, this would use Web Speech API or play an audio file
    if ('speechSynthesis' in window) {
        const utterance = new SpeechSynthesisUtterance(message);
        utterance.lang = 'en-IN';
        utterance.rate = 0.8;
        speechSynthesis.speak(utterance);
    }
}

// Connection status indicator
function updateConnectionStatus(isConnected) {
    const statusIndicator = document.getElementById('connection-status');
    if (statusIndicator) {
        statusIndicator.className = `badge ${isConnected ? 'bg-success' : 'bg-danger'}`;
        statusIndicator.textContent = isConnected ? 'Connected' : 'Disconnected';
    }
}

// Monitor connection status
if (connection) {
    connection.onreconnecting(function() {
        updateConnectionStatus(false);
    });
    
    connection.onreconnected(function() {
        updateConnectionStatus(true);
    });
}
