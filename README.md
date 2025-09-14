# AbhiPay - Digital Payment System

A comprehensive digital payment platform built with ASP.NET Core 9.0, featuring user registration, KYC verification, money transfers, and real-time notifications.

## 🚀 Features

### Core Workflow
1. **User Registration & Profile Setup**
   - User signs up with email/password
   - Links mobile number and bank account
   - Completes KYC verification process

2. **KYC Verification System**
   - Aadhar number verification
   - PAN number validation
   - Bank account verification
   - Real-time status updates

3. **Payment Processing**
   - Send money to any mobile number
   - Payment gateway integration
   - Transaction history tracking
   - Secure transaction processing

4. **Real-time Notifications**
   - WebSocket-based notifications via SignalR
   - Popup notifications for transactions
   - Voice alerts for important updates
   - Real-time dashboard updates

5. **User Dashboard**
   - Modern, responsive interface
   - Transaction history
   - Wallet balance display
   - KYC status monitoring

## 🏗️ Architecture

### Technology Stack
- **Backend**: ASP.NET Core 9.0
- **Database**: SQL Server with Entity Framework Core
- **Authentication**: ASP.NET Core Identity
- **Real-time Communication**: SignalR
- **Frontend**: Bootstrap 5, jQuery, Font Awesome
- **Payment Gateway**: Extensible service architecture

### Project Structure
```
AbhiPay/
├── Controllers/
│   ├── HomeController.cs
│   ├── PaymentController.cs
│   └── UserProfileController.cs
├── Models/
│   ├── UserProfile.cs
│   ├── BankAccount.cs
│   ├── Transaction.cs
│   └── PaymentGatewayResponse.cs
├── Services/
│   ├── IPaymentService.cs
│   ├── PaymentService.cs
│   ├── IKYCService.cs
│   ├── KYCService.cs
│   ├── INotificationService.cs
│   └── NotificationService.cs
├── Hubs/
│   └── NotificationHub.cs
├── Data/
│   └── ApplicationDbContext.cs
├── Views/
│   ├── Home/
│   │   └── Dashboard.cshtml
│   └── Shared/
│       └── _Layout.cshtml
└── wwwroot/
    └── js/
        ├── dashboard.js
        └── signalr.js
```

## 📋 API Endpoints

### User Profile Management
- `POST /api/UserProfile/create-profile` - Create user profile
- `POST /api/UserProfile/add-bank-account` - Add bank account
- `POST /api/UserProfile/submit-kyc` - Submit KYC documents
- `GET /api/UserProfile/profile` - Get user profile

### Payment Operations
- `POST /api/Payment/send-money` - Send money to another user
- `GET /api/Payment/transactions` - Get transaction history
- `POST /api/Payment/webhook` - Payment gateway webhook

## 🔧 Setup Instructions

### Prerequisites
- .NET 9.0 SDK
- SQL Server (LocalDB or full instance)
- Visual Studio 2022 or VS Code

### Installation Steps

1. **Clone the repository**
   ```bash
   git clone <repository-url>
   cd AbhiPay
   ```

2. **Restore packages**
   ```bash
   dotnet restore
   ```

3. **Update connection string**
   Edit `appsettings.json` and update the connection string:
   ```json
   {
     "ConnectionStrings": {
       "DefaultConnection": "Your-SQL-Server-Connection-String"
     }
   }
   ```

4. **Create and update database**
   ```bash
   dotnet ef migrations add InitialCreate
   dotnet ef database update
   ```

5. **Run the application**
   ```bash
   dotnet run
   ```

6. **Access the application**
   - Navigate to `https://localhost:5001`
   - Register a new account
   - Complete profile setup and KYC

## 🔐 Security Features

- **Authentication**: ASP.NET Core Identity with email confirmation
- **Authorization**: Role-based access control
- **Data Validation**: Server-side validation for all inputs
- **Secure Communication**: HTTPS enforcement
- **Webhook Security**: Signature verification for payment webhooks

## 📱 User Workflow

### 1. Registration & Setup
```
User Registration → Email Confirmation → Profile Creation → Bank Account Linking
```

### 2. KYC Process
```
Submit Documents → Automated Verification → Status Updates → Verification Complete
```

### 3. Money Transfer
```
Enter Recipient Details → Amount & Description → Payment Processing → Real-time Notifications
```

### 4. Transaction Monitoring
```
Real-time Updates → Popup Notifications → Voice Alerts → Transaction History
```

## 🔌 Payment Gateway Integration

The system is designed to integrate with various payment gateways:

### Supported Gateways
- Razorpay
- PayU
- Paytm
- Custom payment processors

### Integration Points
- Payment processing service
- Webhook handling
- Transaction status updates
- Error handling and retry logic

## 📊 Real-time Features

### SignalR Implementation
- **Connection Management**: Automatic reconnection
- **User Groups**: Per-user notification channels
- **Message Types**: Transaction updates, KYC status, system alerts

### Notification Types
- **Transaction Notifications**: Success/failure alerts
- **KYC Updates**: Verification status changes
- **System Alerts**: Maintenance, security notifications
- **Voice Alerts**: Audio notifications for important events

## 🧪 Testing

### Manual Testing Scenarios
1. **User Registration Flow**
   - Create account with valid email
   - Verify email confirmation
   - Complete profile setup

2. **KYC Verification**
   - Submit valid Aadhar and PAN
   - Verify bank account details
   - Check status updates

3. **Payment Processing**
   - Send money to valid recipient
   - Verify transaction completion
   - Check notification delivery

4. **Real-time Features**
   - Test SignalR connection
   - Verify popup notifications
   - Check voice alerts

## 🚀 Deployment

### Production Considerations
- **Database**: Use production SQL Server instance
- **Security**: Enable HTTPS, configure CORS
- **Monitoring**: Add logging and health checks
- **Scaling**: Configure load balancing for SignalR
- **Backup**: Implement database backup strategy

### Environment Configuration
```json
{
  "PaymentGateway": {
    "ApiKey": "your-api-key",
    "WebhookSecret": "your-webhook-secret",
    "BaseUrl": "https://api.paymentgateway.com"
  },
  "KYC": {
    "AadharApiUrl": "https://kyc-api.com/aadhar",
    "PanApiUrl": "https://kyc-api.com/pan"
  }
}
```

## 📈 Future Enhancements

### Planned Features
- **Mobile App**: React Native or Flutter app
- **QR Code Payments**: Generate and scan QR codes
- **Bill Payments**: Utility bill payment integration
- **Investment Options**: Mutual funds, stocks integration
- **Analytics Dashboard**: Transaction analytics and insights
- **Multi-currency Support**: International money transfers

### Technical Improvements
- **Microservices Architecture**: Break into smaller services
- **Event Sourcing**: Implement event-driven architecture
- **Caching**: Redis for improved performance
- **Message Queues**: RabbitMQ for async processing
- **API Gateway**: Centralized API management

## 🤝 Contributing

1. Fork the repository
2. Create a feature branch
3. Make your changes
4. Add tests for new functionality
5. Submit a pull request

## 📄 License

This project is licensed under the MIT License - see the LICENSE file for details.

## 📞 Support

For support and questions:
- Create an issue in the repository
- Contact the development team
- Check the documentation wiki

---

**AbhiPay** - Making digital payments simple, secure, and accessible for everyone.
