# Open data

What data this project shares with everybody, and the plan for live numbers from classes. The UNICEF Venture Fund asks for data that is public and up to date, or for a plan to get there.

## Public today

| Data | Where | Form |
|---|---|---|
| 51 drone parts with their values, each with its source | [`data/parts/catalog.json`](../data/parts/catalog.json) | JSON with a [schema](../data/parts/catalog.schema.json) |
| Example builds and what the rules say about them | [`data/parts/fixtures/`](https://github.com/GorkemLale/FlyZone-TwinResQ/tree/main/data/parts/fixtures) | JSON |
| Quiz questions, answers and lessons in three languages | [`data/quiz/bank.json`](../data/quiz/bank.json) | JSON |
| The survey's questions in three languages | [`data/survey/questions.json`](../data/survey/questions.json) | JSON |
| How often each version of the game was downloaded | [GitHub's public interface](https://api.github.com/repos/GorkemLale/FlyZone-TwinResQ-indir/releases) | JSON, always up to date |

Our data is under [CC BY 4.0](../LICENSES/CC-BY-4.0.txt): use it, and name "FlyZone-TwinResQ contributors".

## The plan: live numbers from classes

**State: a plan. Nothing of it is built, and no class's numbers are public.** The team decides about it after the first trial in a school.

A public page on our server, and the same numbers as JSON for other programs:

- how many learners have played, by week;
- how often the AI helper was asked, by kind of question, and how often it could not answer;
- the survey's results: the average for each question and the number of answers.

The rules for it:

1. Totals only. No name, school number, class code or school, and no list of single answers.
2. A number appears only when at least ten learners are behind it, so that nobody can be guessed.
3. A class is counted only when the school and the parents have agreed to exactly this.
4. The learners' records are still deleted after 30 days. Only the daily totals stay.
5. The page says when it was last brought up to date and how each number is counted.

What it takes: the server writes a total for each day before it deletes the records, one page and one JSON address show the totals, and the permission form for schools names them. [PRIVACY.md](../PRIVACY.md) says what is kept today.
