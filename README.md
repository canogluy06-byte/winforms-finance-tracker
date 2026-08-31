# Finans Takip - Cheque & Promissory Note Calendar

> A Windows desktop app for tracking post-dated cheques and promissory notes on a calendar, with due-date notifications, archiving and automatic backups.
>
> *Cek/senet vade takvimi: yaklasan odemeler, bildirim, arsiv ve otomatik yedekleme.*

![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?style=flat-square&logo=dotnet&logoColor=white)
![WinForms](https://img.shields.io/badge/UI-WinForms-0078D4?style=flat-square&logo=windows&logoColor=white)
![SQLite](https://img.shields.io/badge/SQLite-local-003B57?style=flat-square&logo=sqlite&logoColor=white)

## Screenshot

> Anonymised demo build - contains no real financial records.

![Calendar](docs/screenshots/01-calendar.png)

## What it does

| Feature | Detail |
|---|---|
| **Month calendar** | Every due date rendered in its day cell; today is highlighted |
| **Upcoming panel** | Overdue / this-week / this-month totals at a glance |
| **Record entry** | Cheque or note, counterparty, amount, due date, status |
| **Day detail** | Drill into a day to see and settle everything due |
| **Notifications** | A bell panel with toast alerts for approaching due dates |
| **Archive** | Settled records leave the calendar but stay searchable |
| **Auto-backup** | The local database is copied on a schedule; status shown in the footer |

## Code layout

```
Program.cs                Entry point
Forms/MainForm.cs         Calendar shell + month navigation
Forms/VeriGirisFormu.cs   Record entry dialog
Forms/GunDetayFormu.cs    Per-day detail
Forms/ArsivFormu.cs       Archive browser
Controls/DayBox.cs        Custom-drawn calendar cell
Controls/Bildirim*.cs     Notification bell, panel, rows, toasts
Controls/YaklasanKart.cs  Upcoming-summary card
Core/Veritabani.cs        SQLite access layer
Core/Yedekleyici.cs       Backup scheduler
Core/Tema.cs              Central colour and font theme
```

### Design decisions worth noting

- **The UI is hand-drawn, not designer-generated.** `DayBox`, `YaklasanKart` and the notification controls are custom `Control` subclasses with their own `OnPaint`. That keeps rendering consistent across DPI settings, which the stock WinForms controls do not manage well.
- **One theme file.** Every colour and font comes from `Core/Tema.cs`, so restyling the app is a single-file change rather than a hunt through form designers.
- **Backups are automatic, not a menu item.** Financial records are the kind of data people only think about backing up after losing it, so `Yedekleyici` runs on a schedule and reports its state in the status bar.

## Running it

**Requirements:** .NET 8 SDK, Windows

```bash
git clone https://github.com/<user>/winforms-finance-tracker.git
cd winforms-finance-tracker
dotnet run
```

The SQLite database is created next to the executable on first run.

## A note on this repository

Portfolio version. The production database (real counterparties and amounts), build output and installer artefacts are excluded; only source code ships here.
