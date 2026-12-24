# Security

Please report a security problem privately: on this repository's GitHub page open **Security → Report a vulnerability** ([direct link](https://github.com/GorkemLale/FlyZone-TwinResQ/security/advisories/new)). Only the maintainers can read it. Do not open a public issue.

Tell us what you found, how to repeat it, and which version you used: the date of the release or the commit. We are a small team. We answer as soon as we can and tell you when it is fixed.

We fix the newest release of the game, the website and the `main` branch. These parts matter most:

- the server functions in `web/netlify/functions`, which hold the key of the AI provider and limit the questions;
- the class records with names and school numbers, and the teacher's page;
- the Windows `.exe` and what it unpacks.

If you find personal data of a learner anywhere in this project, report it the same way. Please do not copy it or pass it on.
