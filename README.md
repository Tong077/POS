# POS System

A point-of-sale web app for a small shop, built with ASP.NET Core 8 MVC and SQL Server. It sells in two currencies (USD and KHR), tracks stock, customers and debts, and controls what each user can do with role-based permissions.

## Features

- **Sale screen** — pick products, choose a customer and currency, take payment, print a receipt
- **KHQR payment** — shows a Bakong KHQR code for the sale amount
- **Refunds** — refund a sale and put the stock back
- **Cash shifts** — open a shift with a starting amount, close it with the counted cash
- **Products and categories** — with product images
- **Inventory** — stock in, stock history, low-stock alerts and a reorder list
- **Customers** — debts, debt payments and loyalty points
- **Suppliers and expenses**
- **Currency** — set the USD/KHR exchange rate
- **Reports** — sales report by date, export to Excel
- **Telegram** — alerts and a report of the day sent to a Telegram chat
- **Users, roles and permissions** — menus and pages follow the permissions of the role
- **Activity log** — who did what, and when
- **Shop settings** — shop name, address, logo, receipt footer, tax, low-stock level

## Tech stack

| Part | Used |
| --- | --- |
| Framework | ASP.NET Core 8 MVC (.NET 8) |
| Database | SQL Server / LocalDB |
| Data access | Entity Framework Core 8, Dapper |
| Login | ASP.NET Core Identity |
| Payment QR | Bakong KHQR SDK, QRCoder |
| PDF | Rotativa.AspNetCore |
| Paging | X.PagedList |
| UI template | Quixlab (Bootstrap) |

## Getting started

### You need

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- SQL Server or SQL Server LocalDB (comes with Visual Studio)
- Visual Studio 2022, or the `dotnet` command line

### 1. Get the code

```bash
git clone https://github.com/Tong077/POS.git
cd POS
```

### 2. Set up the database

The connection string is in `POS_System/appsettings.json`, under `ConnectionStrings:MyConnection`. By default it uses LocalDB and a database named `pos`:

```json
"MyConnection": "Server=(localdb)\\MSSQLLocalDB; Database=pos;TrustServerCertificate=True;MultipleActiveResultSets=true;"
```

Then choose one:

- **With sample data** — restore `pos.bak` (in the root folder) as a database named `pos`, using SQL Server Management Studio. This gives you the admin user below.
- **Empty database** — create the tables from the migrations:

  ```bash
  cd POS_System
  dotnet tool install --global dotnet-ef
  dotnet ef database update
  ```

### 3. Run

```bash
cd POS_System
dotnet run
```

Open <http://localhost:5032> (or <https://localhost:7168> with the `https` profile). In Visual Studio, open `POS_System.sln` and press F5.

### 4. Log in

**Empty database** — there is no seed user. Open <http://localhost:5032/Account/Register> and create an account. The first person to register becomes Admin. After that, only an Admin can add users.

**Sample database** (`pos.bak`) — it has this admin user:

| Email | Password |
| --- | --- |
| `admin@gmail.com` | `admin123` |

Change this password before you use the app for a real shop.

## How to use

1. **Set the currency** — Currency → set the USD/KHR exchange rate.
2. **Create products** — Products → Create New Product → enter name, category, price and quantity.
3. **Open a shift** — Shift → enter the cash in the drawer.
4. **Make a sale** — Sale page → Add new → select products → customer → currency → Submit. The sale is saved, stock goes down and the customer balance is updated.
5. **Close the shift** — Shift → count the cash and close.

## Settings

Admin changes these on the **Shop Settings** page. The first values come from the `Pos` section of `appsettings.json`; what is saved on the page is kept in the database and wins.

- **Shop** — name, address, phone, logo, receipt footer, tax percent
- **Stock** — low-stock level, days before a reorder warning
- **Points** — points per dollar and the value of one point (0 = off)
- **KHQR** — Bakong account (`name@bank`), name and city. Empty = the POS only records that KHQR was used
- **Telegram** — bot token from @BotFather and chat ID. Empty = off
- **Report of the day** — on/off and the time to send it

## Project structure

```
POS_System.sln
pos.bak                  Sample database backup
POS_System/
  Controllers/           MVC controllers
  Views/                 Razor views
  Models/                Entities and DTOs
  Data/                  EF Core context and Dapper connection
  Service/               Repository interfaces and their services
  Services/              Identity and permission classes
  Middleware/            Authorization logging
  Helpers/               Excel, money, paging, toast helpers
  Migrations/            EF Core migrations
  wwwroot/               CSS, JS, images, Quixlab template
```
