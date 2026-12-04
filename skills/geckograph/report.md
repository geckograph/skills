# Reporting a GeckoGraph defect

`geckograph report` sends us a defect report with the context we need: the CLI version, the app and its environment, the command that failed (the last one to fail in the past day, even if you ran others since; else the last command) and its error code, the last call lines of `geckograph dev` (already masked), and the text you write. It never attaches files or the sign-in it sends with. It hides values that look like keys, tokens or passwords, but only by their shape, so it can miss one: the person reads the whole report before it goes.

## When to offer it

Offer to report only what looks like a defect in GeckoGraph itself:

- a command fails with `API_ERROR`, a `NETWORK` error from the GeckoGraph server, or a crash;
- an error this skill says to stop on, that a rerun does not clear;
- output that contradicts this skill or the GeckoGraph docs (a command says it did something it did not do);
- a step in this skill that cannot work as written;
- a refusal you cannot resolve with what this skill and the command's own message say.

## Do not report

- a bug in the person's own app (its routes, its data, its permissions);
- missing test data, a test account without access, or setup the person can fix in their app or the dashboard;
- a feature that fails validation for a reason in the app;
- a question about how to use GeckoGraph.

## Ask first, every time

1. Ask the person: "Want me to report this to GeckoGraph?" Never report on your own, and never send a report they have not seen.
2. On yes, write what happened in product terms: what you ran, what you expected, what happened instead. Put the summary on the first line: it can become the title of our tracking issue. Never write a company, partner, person or end-user name, a password, a key or the app's data; the app is attached for you.
3. Run `geckograph report --json "<what happened>"` without `--yes`. It sends nothing: it prints the whole report, where it would go, and a digest. (`--json` makes it print, even where your shell looks like a terminal.)
4. Show the person the whole printout, exactly as printed, and ask again: "This is what would be sent. Send it?" Point out anything in it that could be a password, a key or their customers' data: the hiding is best effort.
5. Only on their yes, run the same command with `--yes --confirm <digest>` added (`geckograph report --json "<what happened>" --yes --confirm <digest>`), with the digest from that printout. When it answers `CONFIRMATION_STALE`, the report or where it goes changed: show the person the new printout and ask again. A confirmation is sent once: run again, it answers `Already sent as <id>` and sends nothing.
6. Tell the person the report id it prints, and that `geckograph report --status <id>` says where it stands.

When a widget or MCP conversation shows the problem, add `--conversation <id>`.
