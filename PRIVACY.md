# Privacy

What the game and the website do with data, checked against the code on 24 December 2026. FlyZone-TwinResQ is made for young people, so it collects nothing unless a school switches something on. No lawyer has reviewed this page yet.

## The game

- No account, no advertising, no statistics. Unity's own analytics, crash reports and hardware statistics are switched off in the project.
- The download has no address for the AI helper. Without one the game opens no internet connection: we watched its connections from the start screen to a flight and there were none.
- On the computer it keeps settings only: language, sound, controls and, if a school uses one, the class code. It does not save who played or how well.

## The AI helper in the game (optional)

The helper exists only where somebody has set it up. It works with buttons; the learner types no question.

| Sent with a question | Goes to |
|---|---|
| Which button, the parts on the bench or the quiz answer, and the language | our server function, then the AI provider |
| Name with the first letter of the surname, school number and class code, only when a school has set a class code | our server function only |

- Our function takes the name and the number off before it asks the AI provider. They do not go into our logs.
- With a class code, the function records for each question: name, number, time, which kind of question, and whether an answer came. It does not record the question or the answer.
- The class's teacher can see these records behind a password and can delete them all at once. A daily job deletes what is older than 30 days.
- The records are stored with the company that hosts the website: Cloudflare or Netlify.
- A learner can skip the name card and play everything except the helper.

## The website (Drone Builder)

- No account, no cookies of ours, no tracking. The browser remembers the chosen language.
- The assistant has a text field. What a visitor writes there goes to the AI provider together with the build. We do not store it. The page asks visitors not to write personal details.
- To limit the questions per minute, the assistant's function keeps a visitor's internet address in memory for a short time. It is not written down. Like any web host, the company that hosts the website also sees it.

## Which AI provider

Whoever runs the website chooses it. On the public website none is set up at the moment. For a class, read the provider's rules about children first; [docs/SETUP.md](docs/SETUP.md) names one that suits and one that does not. The helper can also run with an open model on the school's own computer, and then nothing leaves it.

## Before a school sets a class code

Names and school numbers of children are personal data. Get the permission of the school and the parents first, and follow the data protection law of the country: KVKK in Türkiye, the GDPR in the European Union.

## Questions, or something to delete

Ask the class's teacher, who can delete the class's records. For anything else, or if you find personal data where it should not be, write to us privately as described in [SECURITY.md](SECURITY.md).
