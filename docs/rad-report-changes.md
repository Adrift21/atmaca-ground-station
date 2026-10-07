# Report changes (RAD text)

**Applied in RAD version 2.0** (docs/RAD.pdf, built from docs/rad; see its Appendix A). Kept as the record of the
decisions taken in October 2026 on behalf of the team that RAD version 1.0 (docs/RAD-v1.0.pdf) does not describe, or
describes differently. For each one: where it is in the RAD, the current text, the proposed text and why.
The source of version 1.0 (LibreOffice) is not in this repository; version 2.0 was rewritten in docs/rad and contains
these texts. Page numbers refer to RAD-v1.0.pdf. Background and the full list of differences: docs/rad-deviations.md.

| # | RAD place (page) | Change | Related |
|---|---|---|---|
| R1 | 3.3 Packaging, NFR-K2 (p. 35) | Services of the Docker Compose definition; one-time configuration; VM in Turkey | K1, K2, K7 |
| R2 | 3.2.1 UC-15 Log In, Table 21 (p. 22); 3.4.4 UI, Figure 16 (p. 48) | New alternative flow "Forgot password" | G7 |
| R3 | 3.3 Reliability and safety, NFR-R8 (p. 33) | Backups contain the log files and are copied to a team computer | K3, K4 |
| R4 | 3.3 Legal, NFR-L5 (pp. 35–36) | Location of the server and of the backup copies; erasure and backups | K4, K7, K10 |
| R5 | 3.1 Overview (p. 10) | VM in Turkey | K7 |

## R1 – NFR-K2 (Section 3.3, Packaging, page 35)

**Current:** "NFR-K2 The ground station shall be delivered as a Git repository with a Docker Compose definition
(application, PostgreSQL, decoder) that starts the complete system with a single command, and shall be deployed on a
cloud virtual machine for the demonstration."

**Proposed:** "NFR-K2 The ground station shall be delivered as a Git repository with a Docker Compose definition
(application including the decoder, PostgreSQL, map-tile cache, HTTPS proxy and backup service) that starts the
complete system with a single command once a configuration file with the installation's secrets has been created, and
shall be deployed on a cloud virtual machine located in Turkey for the demonstration."

**Why:** the decoder runs as a separate process inside the application container instead of a container of its own
(the process boundary keeps the GPL program separate, NFR-L6); the tile cache (NFR-E3), HTTPS and the daily backup
(NFR-R8) are services of the definition; secrets cannot be part of the repository. Location: see R4.

## R2 – UC-15 Log In (Table 21, page 22) and the login screen (Section 3.4.4, page 48)

**Current (UC-15):** alternative flows: only "15.1 Log out". **Current (mock-up, Figure 16):** "Forgot password? Ask
an administrator."

**Proposed – add to UC-15, Alternative Flows:**

> 15.2 Forgot password
> 1. User selects "Forgot password?" on the login page.
> 2. If an Administrator has set up an e-mail server, GS asks for the e-mail address and sends a time-limited,
>    single-use link for a new password to it if the address belongs to an active account. GS gives the same answer
>    for every address, so that it does not reveal which addresses have accounts.
> 3. User opens the link and enters a new password; GS checks the password policy and saves it.
> 4. Without an e-mail server, GS tells the user to ask an Administrator, who sets a temporary password (UC-16, 16.2).

**Proposed – Section 3.4.4, after "The login screen (Figure 16, UC-15) leads to the dashboard (Figure 17).":**
"Its "Forgot password?" link starts the password reset by e-mail (UC-15, 15.2) or, while no e-mail server is set up,
asks the user to contact an administrator." Figure 16 can stay; if it is redrawn, the text becomes the link
"Forgot password?".

**Why:** team decision to offer the reset by e-mail where it can be configured. Without an e-mail server the behaviour
is the one of the mock-up, so the current text stays true for that case.

## R3 – NFR-R8 (Section 3.3, Reliability and safety, page 33)

**Current:** "… A failed analysis shall never alter or delete existing flights. The database shall be backed up daily,
and a restore shall be tested once before the final demonstration."

**Proposed:** "… A failed analysis shall never alter or delete existing flights. The database and the original log
files shall be backed up daily and kept for 14 days on the server; the backups shall be copied regularly to a computer
of the team, where they can be opened with the development setup. A restore shall be tested once before the final
demonstration."

**Why:** the stored log files are part of the data (re-analysis needs them), and a backup that only exists on the
server is lost with it. Implemented by the backup service (`docs/deployment.md`) and `etc/scripts/pull-backups.ps1`,
`etc/scripts/restore-backup.ps1`.

## R4 – NFR-L5 (Section 3.3, Legal, pages 35–36)

**Current:** "… It shall comply with KVKK Law No. 6698 [7]: collect only the data needed, obtain explicit consent from
guest pilots, restrict access to authenticated users, and erase or anonymise a pilot's data on request (UC-17)."

**Proposed – append:** "The server is located in Turkey, so personal data is not transferred abroad. Copies of the
data exist only in the backups on the server (14 days) and on the encrypted computer of one Administrator (30 days);
they are deleted at the end of the project. Erased or anonymised data (UC-17) disappears from the backups when these
expire."

**Why:** the backup copy on a team computer is outside the access control of the application, so the RAD has to say
where personal data is kept. A server abroad would be a transfer of personal data abroad (KVKK Article 9), which needs
safeguards the project does not have; a server in Turkey avoids it.

## R5 – Overview of the proposed system (Section 3.1, page 10)

**Current:** "The application and the database are packaged with Docker Compose and deployed on a Linux cloud virtual
machine for the demonstration."

**Proposed:** "The application and the database are packaged with Docker Compose and deployed on a Linux cloud virtual
machine in Turkey for the demonstration."

## Checked, no change needed

- **Schedule (Section 4.2 Project Plan, Table 50):** the drone is expected to be assembled around 26 October 2026, before milestone M2
  "Air vehicle assembled and bench-tested" (8 November 2026). The decoder mapping (needs the first bench log) and the
  measurements of SC-9 / NFR-P5 / NFR-P6 on the server follow before M5 and M6 (13 and 20 December 2026).
- **First administrator account (UC-16):** created at installation with the initial password of the configuration
  and forced to change it at the first login; this is the behaviour of UC-16, 16.2, so no new text is needed.
- **Map-tile cache (NFR-E3):** implemented as written.

Earlier differences (sections A, P, T, D and G of docs/rad-deviations.md) are not repeated here; those of kind
"Deviation" also need report text.
