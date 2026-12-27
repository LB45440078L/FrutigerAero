# Aero Mail

A mail program in the style of Windows Vista for several mailboxes at once. Start it from Aero Start, or choose it for e-mail links under **Aero programs > Choose default programs**.

## Which mailboxes work

| Mailbox | How you sign in | What you get |
|---|---|---|
| Gmail | App password, or your browser with your own Google ID | Everything in Aero Mail |
| iCloud, Yahoo | App password | Everything in Aero Mail |
| Outlook.com, Hotmail, Microsoft 365 | Microsoft's own sign-in page | **Outlook on the web** inside a window of Aero Mail |
| Outlook.com, Microsoft 365, with your own Microsoft ID | Your browser | Everything in Aero Mail |
| Others | Address, password and the IMAP and SMTP servers of your provider | Everything in Aero Mail |

"Everything in Aero Mail" means the message list, folders, search, offline copies, drafts, replies, attachments and new-mail notices.

Microsoft no longer accepts passwords from mail programs, only a sign-in for a program that is registered with Microsoft. Frutiger Aero has no registration of its own. That is why Outlook opens on the web unless you add your own ID, as described below.

## App passwords

Gmail, iCloud and Yahoo give out a separate password for each program. They require two-step verification to be on.

- **Gmail:** Google Account > Security > 2-Step Verification > App passwords. Accounts managed by a school or company often do not offer this.
- **iCloud:** account.apple.com > Sign-In and Security > App-Specific Passwords.
- **Yahoo:** Account Security > App passwords.

Type this password in Aero Mail, not your normal one. You can withdraw it at any time in the same place.

## Outlook in the Aero Mail list: your own Microsoft ID

You need a Microsoft Entra directory. Microsoft's instructions ask for an Azure account with a subscription. At a school or company, ask the IT department: many do not let users register or approve programs.

1. Open **entra.microsoft.com > App registrations > New registration**.
2. Choose a name. Under supported account types, choose any Entra ID tenant **and personal Microsoft accounts**.
3. Under **Authentication**, add the platform **Mobile and desktop applications** with the address `http://localhost`. If the page refuses it, add it in the manifest. The port does not matter.
4. Under **API permissions**, add the delegated permissions `IMAP.AccessAsUser.All`, `SMTP.Send` and `offline_access`.
5. Copy the **Application (client) ID** into Aero Mail: **Options > Sign-in**. There is no secret to copy.
6. Add the account again and choose to sign in with the browser.

Some personal Outlook.com mailboxes refuse sending through other programs even then. Aero Mail shows the answer of the server; use Outlook on the web in that case.

## Gmail with the browser: your own Google ID

Only worth it if you do not want an app password.

1. In the Google Cloud console, create a project and set up the consent screen. Add your address as a test user.
2. Under **Clients**, create a client of the type **Desktop app**.
3. Copy the client ID and the client secret into **Options > Sign-in**.

While the project is in the state "Testing", Google ends the sign-in after 7 days and you have to sign in again.

## Privacy and safety

- **Passwords and sign-ins** are kept in the Windows Credential Manager, never in a file. With a browser sign-in, Aero Mail never sees your password.
- **Connections** are always encrypted and certificates are checked. The only exception is a server on this PC itself, such as a mail bridge. Aero Mail talks only to the servers of your mailboxes. There is no server of ours and no usage data.
- **Messages** are shown without scripts, forms or active content. Pictures from the internet stay blocked until you ask for them, because they tell the sender that you have read the message.
- **Senders:** a warning appears when a name pretends to be another address. Links show their real target.
- **Attachments** open as read-only copies that Windows treats as files from the internet. Programs and scripts bring a warning.
- **Copies** of messages for reading offline are in `%LOCALAPPDATA%\FrutigerAero\mail`. They are not encrypted by Aero Mail; they are protected like your other files.
- **Outlook on the web** keeps its own cookies, apart from your browser. It does not sign in with your Windows account by itself.
- **Removing** an account deletes its password, copies and web sign-in from this PC. Mail on the server stays. Removing Frutiger Aero does the same for all accounts; messages that were never sent are first saved to **Documents > Rescued by Frutiger Aero**.

## Limits

- No calendar, contacts or rules. Addresses are suggested from your mail.
- No POP3, no Exchange protocol, no encryption with S/MIME or PGP.
- Messages need the WebView2 runtime of Microsoft, which is part of Windows 11. Without it, they appear as plain formatted text, and Outlook on the web is not available.
- English only.
