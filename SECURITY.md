# Security

Please report a security problem privately: on this repository's GitHub page open **Security → Report a vulnerability** ([direct link](https://github.com/GorkemLale/FlyZone-TwinResQ/security/advisories/new)). Only the maintainers can read it. Do not open a public issue. While this repository is private, use the same form of our [download page](https://github.com/GorkemLale/FlyZone-TwinResQ-indir/security/advisories/new).

Tell us what you found, how to repeat it, and which version you used: the date of the release or the commit. We are a small team. We answer as soon as we can and tell you when it is fixed.

We fix the newest release of the game, the website and the `main` branch. These parts matter most:

- the server functions in `web/netlify/functions` and `web/worker`, which stand between the game and the AI: they limit the questions and, on Netlify, hold the provider's key;
- the class records with names and school numbers, and the class panel that shows them;
- the Windows `.exe` and what it unpacks.

If you find personal data of a learner anywhere in this project, report it the same way. Please do not copy it or pass it on.
