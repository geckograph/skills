# Shared environments: what each one uses, and who changes it

Read this when the person asks which version Staging or Live uses, why one did not change, or how to make one change. A page gets its environment's version for the tools number its build carries (`data-tools`), so deploying a build with a new committed number is what ships that release to the environment's pages: there is no dashboard step for it, except that with Approval on, an internal environment waits until a person approves it. An environment that follows your code moves with each build on its own. Everything else that changes a shared environment (Staging, Live, and any others the team adds) is a person's act in the GeckoGraph dashboard: hold, resume following, approve, roll back. No command, CI step or API key does those, so never try. Your part is to read the state with the CLI and tell the person exactly where to click.

## Words

- **Version**: a saved snapshot of what the chat assistant knows about the app: its features and the actions it can take. A new scan or a published edit makes a new one, such as v4.2.
- **Published**: finished and ready for environments to use. A draft is not published, so no environment uses it yet. Publishing a draft (`geckograph publish --version <draft>`, or Publish in the dashboard) makes the environment it was opened for serve it to pages that send its tools number: the publish holds that environment on it, whatever its state. Every other environment follows its own state (below): one that is following switches to it, one that is held or waiting for approval does not until someone resumes or approves. Your personal environment, which the local widget uses, never gets another environment's draft: repairs are made and tried there, then `geckograph promote --env <env>` sends them to that environment's draft.
- **Tools number**: the number the app's code sends with the widget (`data-tools`) to say which actions that build was made with. Pages running older code get the version made for their number, so they keep working. Only `geckograph release` issues a new one, and an environment's pages get it once a build that carries it is deployed there.

## The three states

Every shared environment is in exactly one of these for each tools number its pages report; the state decides which version of that number it uses. An environment that follows your code is the exception: each page says which build it is, and the environment uses the version made for that build, so none of the three applies to it.

- **Following**: the environment switches to each new version automatically, as soon as it is published. Users' chat assistant uses the new version on their next message. New environments start here.
- **Approval**: new versions wait until someone on the team approves them. Until then the chat assistant keeps using the version it has now. Approval is one switch for the whole app, not per environment.
- **Held**: the environment stays on its current version, even when a new one is published, until someone presses Resume following. That happens after an edit is saved there, after a rollback, or when someone holds it. A hold is never permanent.

## Who does each action

A person does all of these in the dashboard. Give the page, the card and the button by name.

| Action | Where the person clicks | What happens |
| --- | --- | --- |
| Hold | Environments page, the environment's card, **Hold on vX** (or Versions page, the version's row, **Hold an environment on this version**) | The environment stays on that version until someone resumes following. |
| Resume following | Environments page, the held environment's card, **Resume following** | The hold ends. The environment switches to the newest published version now (or waits for approval, when Approval is on). |
| Approve | Environments page, the environment's card, **Review and approve** | The environment switches to the waiting version. Users get it from their next message. |
| Roll back | Environments page, the environment's card, History, **Roll back to vX** | The environment switches back to that older version and is held there. |
| Approval on or off | Environments page, top, **Approval for new versions: On / Off (all environments)** | On: no environment switches to a new version until someone approves it. Off: every environment that is not held switches to the newest version now. |

The dashboard asks the person to confirm each of these on a customer-facing environment such as Live.

## What you can do from the CLI

- Read: `geckograph list_versions` shows each version and the version each shared environment is set to (`on Live`, `on Staging`), then, under Served by tools number, what a page reporting each number gets there. `geckograph read_knowledge_graph`, `geckograph list_features`, `geckograph show_feature --id <id> --env <environment>` and `geckograph show_tool --tool <name> --env <environment>` show what a version holds, by the environment's name as `list_versions` prints it (`Development`, say); `--tools <n>` instead reads what release <n> holds, and changes no selection.
- Pick what you work on: `geckograph switch_app <slug>` and `geckograph switch_version <version>`.
- Your personal environment, your own copy of the graph, which you use on your local pages, and which anyone you give the tunnel link to uses as a preview (with writes, billed to your organization) while `geckograph dev` runs: `geckograph dev` (`--latest --from <env>` makes a new copy from what that environment serves, with your local edits and the `geckograph.yml` tools put back), `geckograph relearn` (builds `geckograph.yml`'s code lines into tools there), and repairs with `--env personal`, sent to a shared environment's draft with `geckograph promote --env <env>`.
- A new tools number for changed code: `geckograph release`, checked with `geckograph check --tools <n>`.
- Edits to a shared environment land in its draft, and reach the environment when the draft is published (`geckograph publish --version <draft>`, or Publish in the dashboard): `geckograph edit_feature --env staging --input <json>`, `geckograph content --env staging --input <json>`, `geckograph accept_scan_proposal --id <id> --env staging`.
- Checks: `geckograph validate --env staging --id <id>`, `geckograph list_validation_failures --env staging`, `geckograph rescan --env staging`.

## If the person wants…

| The person wants | Do this |
| --- | --- |
| Live to use the newest version | Run `geckograph list_versions`. Then tell them: on the Environments page, on Live's card, press **Review and approve** (Approval on) or **Resume following** (Live is held). If Live is Following it already switches on its own once the version is published. |
| Live to stop changing for now | Tell them: on the Environments page, on Live's card, press **Hold on vX**. |
| Live back on an older version | Tell them: on Live's card, open History and press **Roll back to vX**. Live is then held there. |
| New versions to wait for a person | Tell them: at the top of the Environments page, set **Approval for new versions** to On. |
| A change in the code to reach Staging | Open the pull request. When the build with its committed tools number deploys to Staging, Staging's pages get that release; there is no dashboard step for it. An environment that follows the code moves with the build on its own. Only when Approval is on and the release waits, tell them to press **Review and approve** on Staging's card. |
| A new release (tools number) on Development, Staging or Live | Deploy the build that carries the number to that environment. Nothing is done in the dashboard for it, except when Approval is on and the environment is not customer-facing: then the release waits, and the person presses **Review and approve** on that environment's card. Run `geckograph list_versions` and read Served by tools number to see what each number gets there. |
| To know why Staging did not change | Run `geckograph list_versions`. If its pages report an older tools number, the build with the new number is not deployed there yet. Otherwise say which state it is in and which button changes it. |

## Messages the person may see

| Message | What it means, and what to say or do |
| --- | --- |
| "It's staying on its current version for now. There's no newer version for it to switch to yet." | Resume following found nothing newer. Publish a new version (or roll back to an older one), then press Resume following again. |
| "v3.8 was changed after it was published (or never was), so no environment can use it." | That version can't be used. The environment still uses its current version. Publish it again, or pick another version. |
| "No versions yet." | The first scan of the app hasn't finished. Ask the person to run it from the dashboard; it makes v1.0. |
| "Nothing is waiting for approval because Approval for new versions is off." | There is nothing to approve. Approval is off, so environments that are not held already switch on their own. |
| "There's no new version waiting for approval on tools number 0." | Publish a new version first. |
| "There's nothing on tools number 0 it can stay on right now. Pick a published version to hold it on." | Tell the person to pick a version in the hold dialog. |
| "Users can sign in, but the chat assistant can't take any other action until…" | The card names what is missing: an approval, a version published again, or a first version. Tell the person that step. |
| "Your personal environment always uses your own work in progress, so it can't be held or approved." | Hold, Resume following and Approve are for shared environments only. |
