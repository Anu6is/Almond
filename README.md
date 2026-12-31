<h1 align="center" style="font-size:28px; line-height:1"><b>Almond</b></h1>

<div align="center">
	<img alt="Icon" src="images/almond.jpg" width="150px">
</div>

---

Almond is a companion application developed to integrate with the [Cashew](https://github.com/jameskokoska/Cashew) budgeting app. Built with C# and powered by GitHub Actions, Almond generates [AppLinks](https://github.com/jameskokoska/Cashew?tab=readme-ov-file#app-links) from financial transaction emails, enabling quick and easy recording in Cashew.

---

> [!NOTE] 
> 
> ### This was developed for personal use and the required Google App has not been published.
> ### As such, you would need to create your own Google Cloud Project.
> 

## How It Works 
**Almond** operates on a GitHub workflow, running at regular intervals to automatically scan your emails for financial transaction messages based on personalized filters. It extracts key details using a customizable regex, then creates a **Cashew** AppLink. This AppLink is packaged as a notification and sent to your chosen destination. By default, Almond integrates with **GMail** for email scanning and **Pushbullet** for notifications.

## Getting Started

### Part 1: Create a Google Cloud project

- Go to the [Google Cloud Console](https://console.cloud.google.com/)
- Click "Create Project"... name it Almond
- Navigate to "APIs & Services" > "Library"
- Search for "Gmail API" and enable it
- Go to "APIs & Services" > "OAuth consent screen"
- Choose User Type
- Fill in required information (app name, user support email, etc.)
- Add the Gmail API scope: https://www.googleapis.com/auth/gmail.modify
- Complete the OAuth consent screen setup
- Go to "APIs & Services" > "Credentials"
- Click "Create Credentials" and select "OAuth client ID"
- Choose "Desktop app" as the application type
- Download the client configuration file

> [!IMPORTANT]
> If your OAuth consent screen remains in **Testing** mode, Google OAuth refresh tokens expire after **7 days**. Publish the consent screen to avoid weekly expiry, or be ready to re-authorize locally and update `EMAIL_TOKEN` whenever the token expires.

### Part 2: Configure the Application

- Clone this repository.
- Update the `appsettings.json` file locally.
- Build and run the solution.
- After authorizing with Google, save the retrieved token data.
   - The token data will be displayed in the console output.

### Part 3: Set Up GitHub Secrets and Variables
- Navigate to the **Settings** tab in your repository
- Expand **Secrets and Variables** in the left panel
- Select **Actions**
- Select **New Environment Secret**
- Create a **Production** environment
- Add the required **Secrets** and **Variables**

### Configurations 
#### Appsettings 
```json
{
  "EMAIL_QUERY": "is:unread from:xxx@mybank.com subject:(credit card)",
  "EMAIL_TOKEN": "",
  "EMAIL_CLIENT_ID": "xxx-123.apps.googleusercontent.com",
  "EMAIL_CLIENT_SECRET": "G-xxx",
  "NOTIFICATION_TOKEN": "o.xxx",
  "NOTIFICATION_DESTINATION": "personal@gmail.com",
  "REGEX_PATTERN_AMOUNT": "(?:for |made.*?for )\\$(\\d+(?:\\.\\d{2})?)\\s+\\w+",
  "REGEX_PATTERN_TITLE": ".*?at\\s+(.+?)\\s+on",
  "REGEX_PATTERN_ACCOUNT": ".*?(?:Credit Card|card) \\*{3}(\\d+)",
  "ACCOUNT_MAP": "{\"1234\": \"Chase\", \"5678\": \"VISA\", \"9999\": \"MasterCard\"}"
}
```
Leave `EMAIL_TOKEN` empty until initial authorization with Google.

> [!NOTE]
> `src/CashewFormatter.cs` concatenates the regex patterns in order: `REGEX_PATTERN_AMOUNT` → `REGEX_PATTERN_TITLE` → `REGEX_PATTERN_ACCOUNT`. Capture groups must match that order inside the target email text.
>
> You can open the standalone offline helper [`tools/regex-helper.html`](tools/regex-helper.html) directly in a browser (no backend or build step required) to test your bank alert regexes, preview the generated Cashew AppLink, and copy properly escaped JSON for `ACCOUNT_MAP`, `appsettings.json`, and GitHub Actions.

#### Secrets 
```yml
EMAIL_TOKEN: {"AccessToken":"xxx...","TokenType":"Bearer","ExpiresInSeconds":3599,"RefreshToken":"...","Scope":"https://www.googleapis.com/auth/gmail.modify",...}
EMAIL_CLIENT_ID: xxx-123.apps.googleusercontent.com
EMAIL_CLIENT_SECRET: G-xxx
NOTIFICATION_TOKEN: o.xxx
NOTIFICATION_DESTINATION: personal@gmail.com
ACCOUNT_MAP: {"1234": "Chase", "5678": "VISA", "9999": "MasterCard"}
```		
#### Variables
```yml
EMAIL_QUERY: is:unread from:xxx@mybank.com subject:(credit card)      
REGEX_PATTERN_AMOUNT: (?:for |made.*?for )\$(\d+(?:\.\d{2})?)\s+\w+
REGEX_PATTERN_TITLE: .*?at\s+(.+?)\s+on
REGEX_PATTERN_ACCOUNT: .*?(?:Credit Card|card) \*{3}(\d+)
```

### Optional Settings
Add these as GitHub Actions variables (or to `appsettings.json`). Leave them unset to keep the defaults.

| Key | Default |
|---|---|
| `CASHEW_ENDPOINT` | `addTransaction` (`addTransactionRoute` opens Cashew for review) |
| `CURRENCY_SYMBOL` | `$` |
| `NOTIFICATION_TITLE_TEMPLATE` | `New Credit Card Transaction - {currency}{amount}` |
| `NOTIFICATION_BODY_TEMPLATE` | `Purchase made at {title}` |

Templates support `{currency}`, `{amount}`, `{title}` and `{account}`.

## CLI Modes

Running Almond with no arguments preserves the standard workflow (fetch unread matching emails from Gmail, push Cashew AppLink notifications, and mark published emails as read):

```bash
dotnet run --project src/Almond.csproj
```

To verify your regex patterns, `ACCOUNT_MAP` mappings, and generated Cashew AppLinks offline against a local sample email file without touching Gmail or Pushbullet:

```bash
dotnet run --project src/Almond.csproj -- --test-regex ./sample-email.txt
```

To fetch matching emails from Gmail and print the resulting Cashew AppLinks without sending notifications or modifying email read/label state:

```bash
dotnet run --project src/Almond.csproj -- --dry-run
```

## Development & Testing

Run the solution build and unit test suite locally with:

```bash
dotnet restore
dotnet build --configuration Release --no-restore
dotnet test --configuration Release --no-build
```

The test project lives in `tests/Almond.Tests` (xUnit) and runs automatically via [`.github/workflows/ci.yml`](.github/workflows/ci.yml) on pushes and pull requests to `master`. Add new test fixtures here as email decoding and parser changes are introduced.

### Logging Guidelines

Keep default-level logs sanitized so CI output never leaks sensitive financial data or credentials:

- Do **not** log raw email bodies, snippets, OAuth/notification tokens, or full transaction amounts at default log levels.
- Prefer non-sensitive diagnostics such as message IDs, counts, HTTP status codes, and boolean presence flags (e.g., whether amount, title, or account matched).
