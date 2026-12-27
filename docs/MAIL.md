# Aero Mail

A mail program for several mailboxes at once, in the glass look of the theme. Start it from Aero Start, or choose it for e-mail links under **Aero programs > Choose default programs**.

## Setting up a mailbox

Type your address and press **Continue**. Aero Mail finds out which service keeps your mail, also for the address of a school, a company or your own domain. You can also pick the service yourself. You sign in inside Aero Mail; no browser opens.

| Mailbox | How you sign in | What you get |
|---|---|---|
| Outlook.com, Hotmail, Microsoft 365 | Microsoft's own page, inside Aero Mail | **Outlook on the web** in a window of Aero Mail |
| Gmail | An app password. Google's page for it opens inside Aero Mail | Everything in Aero Mail |
| Gmail, without an app password | Google's own page, inside Aero Mail | **Gmail on the web** in a window of Aero Mail |
| iCloud, Yahoo | An app password | Everything in Aero Mail |
| Others | Address and password. The servers are found automatically where possible | Everything in Aero Mail |

"Everything in Aero Mail" means the message list, folders, search, offline copies, drafts, replies, attachments and new-mail notices.

**Why not simply your normal password?** Microsoft and Google no longer accept it from mail programs. They want each program to be registered with them, and Frutiger Aero is not. Google also forbids that kind of sign-in inside a program. The ways in the table work without a registration. If you have an ID of your own, see below.

**Sign in with the account I use for Windows** is a box in the Outlook step. If you tick it, Microsoft's page may use the account you are signed in to Windows with, so you do not type a password. It is off at first.

## App passwords

Gmail, iCloud and Yahoo give out a separate password for each program. They require two-step verification to be on.

1. In the Gmail step, press **Get an app password from Google...**. The page opens in a window of Aero Mail; the buttons for Apple and Yahoo work in the same way.
2. Sign in, type a name such as "Aero Mail" and choose **Create**.
3. Copy the letters, press **Paste** below the page and then **Use this password**.

Accounts managed by a school or company often do not offer app passwords. You can withdraw one at any time on the same page.

## Outlook in the Aero Mail list: your own Microsoft ID

You need a Microsoft Entra directory. Microsoft's instructions ask for an Azure account with a subscription. At a school or company, ask the IT department: many do not let users register or approve programs.

1. Open **entra.microsoft.com > App registrations > New registration**.
2. Choose a name. Under supported account types, choose any Entra ID tenant **and personal Microsoft accounts**.
3. Under **Authentication**, add the platform **Mobile and desktop applications** with the address `http://localhost`. If the page refuses it, add it in the manifest. The port does not matter.
4. Under **API permissions**, add the delegated permissions `IMAP.AccessAsUser.All`, `SMTP.Send` and `offline_access`.
5. Copy the **Application (client) ID** into Aero Mail: **Options > Sign-in**. There is no secret to copy.
6. Add the account again. Microsoft's page opens in a window of Aero Mail.

Some personal Outlook.com mailboxes refuse sending through other programs even then. Aero Mail shows the answer of the server; use Outlook on the web in that case.

## Gmail with your own Google ID

Only worth it if you want Gmail in the normal list without an app password. This is the one case in which your browser opens, because Google allows this sign-in only there.

1. In the Google Cloud console, create a project and set up the consent screen. Add your address as a test user.
2. Under **Clients**, create a client of the type **Desktop app**.
3. Copy the client ID and the client secret into **Options > Sign-in**.

While the project is in the state "Testing", Google ends the sign-in after 7 days and you have to sign in again.

## Privacy and safety

- **Passwords and sign-ins** are kept in the Windows Credential Manager, never in a file. What you type on the pages of Microsoft and Google is not read by Aero Mail.
- **Pages inside Aero Mail** show their address at the top, and only encrypted pages may open there. Check the address before you type a password. Google sometimes refuses its page outside a browser; Aero Mail then says so and offers the app password instead.
- **Finding your service:** the part of your address after the @ is looked up in the internet's address book (DNS), through the DNS server Windows uses. Your full address is not sent.
- **Connections** are always encrypted and certificates are checked. The only exception is a server on this PC itself, such as a mail bridge. Aero Mail talks only to the servers of your mailboxes. There is no server of ours and no usage data.
- **Messages** are shown without scripts, forms or active content. Pictures from the internet stay blocked until you ask for them, because they tell the sender that you have read the message.
- **Senders:** a warning appears when a name pretends to be another address. Links show their real target.
- **Attachments** open as read-only copies that Windows treats as files from the internet. Programs and scripts bring a warning.
- **Copies** of messages for reading offline are in `%LOCALAPPDATA%\FrutigerAero\mail`. They are not encrypted by Aero Mail; they are protected like your other files.
- **Outlook and Gmail on the web** keep their own cookies, apart from your browser. Your Windows account is used only if you tick the box for it.
- **Removing** an account deletes its password, copies and web sign-in from this PC. Mail on the server stays. Removing Frutiger Aero does the same for all accounts; messages that were never sent are first saved to **Documents > Rescued by Frutiger Aero**.

## Keys and accessibility

F1 shows all keys. The most useful ones:

| Keys | What they do |
|---|---|
| F6, Shift+F6 | Next or previous part of the window |
| Ctrl+N, Ctrl+R, Ctrl+Shift+R, Ctrl+F | New message, reply, reply to all, forward |
| Ctrl+Q, Ctrl+U, Ctrl+G | Mark as read, as unread, set the flag |
| Ctrl+E | Search |
| Ctrl+Plus, Ctrl+Minus, Ctrl+0 | Text size of the message |
| Ctrl+Enter | Send |

- Every control has a name, pages have headings, and results, errors and progress are announced to screen readers.
- Text follows the size set in Windows under **Accessibility > Text size**.
- With a contrast theme, Aero Mail uses its colours and turns the glass off.
- Movement stops when animations are off in Windows.

## Limits

- No calendar, contacts or rules. Addresses are suggested from your mail.
- No POP3, no Exchange protocol, no encryption with S/MIME or PGP.
- Messages need the WebView2 runtime of Microsoft, which is part of Windows 11. Without it, they appear as plain formatted text, and the web pages of Outlook and Gmail are not available.
- English only.
