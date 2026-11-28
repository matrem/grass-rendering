# Git workflow - GrassRendering

Work happens on **one branch per phase** of the [implementation plan](Implementation/README.md). A phase reaches `main` through a pull request after its stop and review, and a **tag** marks where it ends. So `main` always holds finished, tested phases.

| Convention | Value |
|---|---|
| Branch | `phase-<number>-<short name>`: `phase-1-spikes`, `phase-2-core` |
| Sub-phase (1b) | Stays on its phase's branch: Phase 1b continues on `phase-1-spikes` |
| Tag | `phase-<number>` on the merge commit in `main`: `phase-0`, `phase-1` |
| Commit | Small steps (one item, one fix), message `Phase 2 - item 3: arena and block pools` |

Contents: [Coming from SVN](#coming-from-svn) · [Start a phase](#start-a-phase) · [During the phase](#during-the-phase) · [End of the phase: merge into main](#end-of-the-phase-merge-into-main) · [After the merge: tag, then clean up](#after-the-merge-tag-then-clean-up) · [Using the tags](#using-the-tags) · [Special cases](#special-cases) · [Seeing the history](#seeing-the-history) · [Reviewing diffs in VS Code](#reviewing-diffs-in-vs-code)

## Coming from SVN

| SVN | Git |
|---|---|
| `svn commit` sends straight to the server | `git commit` stays on your PC; `git push` sends it to GitHub |
| A branch is a copy of a folder on the server (`svn copy`) | A branch is a label on a commit: free and instant |
| Switching branch = another checkout folder | `git switch` changes the files in place, in the same folder |
| `svn update` | `git pull` |
| TortoiseSVN "Diff with base" | VS Code Source Control view (Ctrl+Shift+G), click a file |

## Start a phase

1. Check that nothing is left uncommitted: `git status`. Commit and push on `main` what is not phase work (a fix, a doc) before branching:
    ```
    git switch main
    git pull
    git add <files>
    git commit -m "Short message"
    git push
    ```
2. Create the branch and switch to it (`-c` = create; the files do not change):
    ```
    git switch -c phase-2-core
    ```
3. Push it once, as a backup (`-u` links it: a plain `git push` is enough afterwards):
    ```
    git push -u origin phase-2-core
    ```
4. Check: `git branch -vv` shows `* phase-2-core ... [origin/phase-2-core]`.

## During the phase

```
git status          # what changed; new files show as "untracked"
git diff            # the content of the changes
git add -A          # stage everything, new .meta files included
git commit -m "Phase 2 - item 3: arena and block pools"
git push
```

- **Unity:** always commit a `.meta` file with its asset; `git add -A` takes both.
- **Commit before switching branch:** otherwise git carries the uncommitted changes to the other branch, or refuses to switch.
- **Switching with the Editor open** is fine: Unity reimports the changed files (`Library/` is not versioned).
- **Unity reserialization:** Unity sometimes rewrites settings assets it saves (format upgrade, list order). Commit it with a clear message ("Unity 6000.6 reserialization") so nobody looks for a hidden change.
- **Never commit:** LibreOffice lock files `.~lock.*#` (a CSV still open); `Logs/` and `Builds/` are ignored.
- **Git LFS** must be installed before cloning (large binary assets, rules in `.gitattributes`).

## End of the phase: merge into main

After the phase's stop and review, merge through a pull request: it shows the whole phase as one diff.

**Pull request on GitHub (recommended)**

A pull request is a GitHub feature, not a git one: it is opened on the website (or with the GitHub CLI, below).

1. Everything committed and pushed: `git status` clean, then `git push`.
2. Open https://github.com/matrem/grass-rendering. After a push, a yellow banner "phase-2-core had recent pushes" offers **Compare & pull request**. Without the banner: **Pull requests > New pull request**, base `main`, compare `phase-2-core`.
3. Title: `Phase 2 - Core pipeline`, then **Create pull request**.
4. Review the "Files changed" tab. For `.md` files, the document icon "Display the rich diff" shows the rendered Markdown with additions in green and removals in red.
5. Click **Merge pull request** (the default, "Create a merge commit"), then **Confirm merge**. Do not pick "Squash and merge" or "Rebase and merge" in the button's menu: they put the phase on `main`'s line without a merge commit, and the phase lane disappears from the history graph. The merge commit keeps the lane for good, even after the branch is deleted (Seeing the history, below).

**GitHub CLI (optional).** `gh` is a separate program from git (Git for Windows does not include it). It opens and reads pull requests from the terminal, and lets an AI agent check them. Install it once, then open a new terminal:
```
winget install --id GitHub.cli
gh auth login        # GitHub.com, HTTPS, login with a web browser
```
Then step 2 and 3 become:
```
gh pr create --base main --head phase-2-core --title "Phase 2 - Core pipeline"
```

**Local merge (without GitHub)**

```
git switch main
git merge --no-ff phase-2-core    # --no-ff keeps a merge commit: the phase stays visible in the history
git push
```

## After the merge: tag, then clean up

1. Tag the merge commit on an up-to-date `main` and push the tag (`git push` alone does not push tags):
    ```
    git switch main
    git pull
    git tag -a phase-2 -m "Phase 2 - Core pipeline done"
    git push origin phase-2
    ```
2. Delete the finished branch. **Why:** a branch is only a label on a commit. After the merge every commit of the phase is in `main` and the tag marks its end, so the label adds nothing. Deleting it keeps `git branch` and GitHub's branch list showing only the work in progress, and avoids committing by mistake on a finished branch. Nothing is lost: the history, the commits and the tag stay. SVN comparison: removing a branch folder already merged into trunk, except that git keeps its whole history. It is optional; a kept branch only clutters the lists.
    ```
    git branch -d phase-2-core                # local label; -d refuses if the branch is not fully merged
    git push origin --delete phase-2-core     # the copy on GitHub
    ```
    GitHub can also delete it from the merged pull request page (**Delete branch**); the local label then still needs `git branch -d`. `git fetch --prune` removes the local trace (`origin/phase-2-core`) of branches deleted on GitHub.
3. Start the next phase from `main` (Start a phase, above).

A past phase can be tagged afterwards on its commit, for example Phase 0 (commit `bbb4a2c`):
```
git tag -a phase-0 bbb4a2c -m "Phase 0 - Project setup done"
git push origin phase-0
```

## Using the tags

The start of a phase is the tag of the previous one.

| To | Command |
|---|---|
| List the tags | `git tag` |
| See the tags in the history | `git log --oneline --graph --decorate --branches --remotes --tags` (graphical: see Seeing the history) |
| Everything a phase changed | `git diff phase-1 phase-2` |
| The commits of a phase | `git log --oneline phase-1..phase-2` |
| The project as it was at the end of a phase (read only) | `git switch --detach phase-1`, then `git switch main` to come back |

On GitHub, the tags are under Code > Tags; each one can be downloaded as a zip of that state.

## Special cases

| Situation | Command |
|---|---|
| Typo in a branch name, not pushed yet (`src refspec ... does not match any` on push) | `git branch -m phase-2-core` renames the current branch |
| Throw a branch away (a failed spike): `main` was never touched | `git switch main`, then `git branch -D phase-2-core` (capital D forces it) |
| See all branches and where you are | `git log --oneline --graph --decorate --branches --remotes --tags` |
| Diff of the whole phase | `git diff main...phase-2-core` |
| Whole file shown as changed (line endings) | `git diff --ignore-cr-at-eol`; in VS Code, "Ignore Trim Whitespace" in the diff editor's `...` menu |

## Seeing the history

The history is a straight line until a phase branch is merged into `main`; after that, the graph shows one lane per branch. The lanes come from the merge commits (a merge commit has two parents: the previous `main` commit and the last commit of the phase), not from the branch names: deleting a merged branch only removes its label at the top of its lane. The merge message ("Merge pull request #1 from matrem/phase-1-spikes") and the tag still name the phase.

- **VS Code:** Source Control view (Ctrl+Shift+G), **Graph** section: lanes, branches and tags; click a commit to see its files.
- **gitk** (included with Git for Windows): `gitk --branches --remotes --tags &` in Git Bash.
- **GitHub:** Insights > Network.
- **Terminal:** `git log --oneline --graph --decorate --branches --remotes --tags`. Avoid `--all`: it also lists local references other tools create, for example AI agent checkpoints under `refs/agents/...` ("Agent host session ... - turn N" commits). They are never pushed and not part of any branch.

## Reviewing diffs in VS Code

- Source Control view (Ctrl+Shift+G): click a file under Changes for a side-by-side diff.
- Next / previous change: Alt+F5 / Shift+Alt+F5. Compact list of the changes: F7.
- Long lines (the docs): Alt+Z for word wrap; "Collapse unchanged regions" in the diff editor's `...` menu.
- The Markdown preview cannot show a diff: diff the source, open the preview beside it (Ctrl+K V), or use GitHub's rich diff on the pull request.
- A whole branch in VS Code, once configured:
    ```
    git config --global diff.tool vscode
    git config --global difftool.vscode.cmd 'code --wait --diff "$LOCAL" "$REMOTE"'
    git difftool main...phase-2-core
    ```
