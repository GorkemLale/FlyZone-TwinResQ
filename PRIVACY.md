# Privacy

What the game and the website do with data, checked against the code on 25 December 2026. FlyZone-TwinResQ is made for young people, so it keeps nothing about a learner unless a school switches something on. No lawyer has reviewed this page yet.

## The game

- No account, no advertising, no statistics. Unity's own analytics, crash reports and hardware statistics are switched off in the project.
- It connects only to our server, and only when a learner asks the AI helper, signs in to a class or answers the survey. What could not be sent then goes out when the garage opens the next time. Whoever does none of this opens no internet connection: we watched the game from the start screen to a flight and there was none.
- On the computer it keeps settings only: language, sound, controls and, if a school uses one, the class code. Survey answers that could not be sent wait there too, without a name. It does not save who played or how well.

## The AI helper, the class and the survey

The helper and the survey work with buttons; the only things a learner types are the name, the number and the class code, in the game or on the website's registration page. Registration, sign-in and survey work only after a school has set a class code on the server. Nobody has to give a name to ask the helper.

| What | When | Goes to |
|---|---|---|
| Which button, the parts on the bench or the quiz answer, and the language | with each question to the helper | our server function, then the AI provider |
| Name with the first letter of the surname, school number and class code | when a learner registers on the website or signs in to the class in the game, and with each question of theirs | our server function only |
| The survey's answers, the class code and a random number | when a learner has finished the survey | our server function only |

- Our function takes the name and the number off before it asks the AI provider. They do not go into our logs.
- With a class code it records for each registration and each sign-in: name, number and time. For each question: name, number, time, which kind of question, and whether an answer came. It does not record the question or the answer. A question without a sign-in is counted without a name.
- A survey is kept as its day, its answers and the random number, by which a survey that was sent twice counts once. It has no name, no school number and no time. Where only one learner answered on a day, people in the class can still guess whose it is.
- The class panel shows all this behind a password. Whoever has the password can see it: the teacher and, if you give it to them, the project's team. There the learners' records and the survey can be deleted. A daily job deletes the learners' records after 30 days; the survey stays until somebody deletes it.
- The records are stored with Cloudflare, where our server runs.
- To limit the questions per minute, the server keeps the internet address of whoever asks in memory for a short time. It is not written down. Cloudflare sees it too, like any web host.
- A learner can play without signing in. The helper answers then too, until the visitors of the game and the website have had their 100 answers of that day. The survey can be skipped as well, one question or all of it.

## The website

- No account, no cookies of ours, no tracking. The browser remembers the chosen language, nothing else.
- The registration page (`/kayit`) sends name, school number and class code to our server function, as the game does. The page says who sees them and when they are deleted.
- The assistant of the Drone Builder has a text field. What a visitor writes there goes to the AI provider together with the build. We do not store it. The page asks visitors not to write personal details.
- To limit the questions per minute, the assistant's function keeps a visitor's internet address in memory for a short time. It is not written down. Like any web host, the company that hosts the website also sees it.
- The game's download lies on GitHub. GitHub sees the internet address of whoever downloads it.

## Which AI provider

Our server uses Cloudflare Workers AI with the open model Gemma 4. Cloudflare says that it [does not train models with the questions and does not keep them](https://developers.cloudflare.com/workers-ai/platform/data-usage/). Whoever runs a server of their own chooses the provider and should read its rules about children first; [docs/SETUP.md](docs/SETUP.md) names one that suits and one that does not. The helper can also run with an open model on the school's own computer, and then nothing leaves it.

## Before a school sets a class code

Names and school numbers of children are personal data. Get the permission of the school and the parents first, tell them who can open the class panel, and follow the data protection law of the country: KVKK in Türkiye, the GDPR in the European Union.

## Questions, or something to delete

Ask the class's teacher, who can delete the class's records. For anything else, or if you find personal data where it should not be, write to us privately as described in [SECURITY.md](SECURITY.md).
