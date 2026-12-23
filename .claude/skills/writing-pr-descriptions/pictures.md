# Pictures for a pull request

A screenshot for anything visible. A GIF only when movement or a sequence matters: short, small, under 5 MB.
- A desktop app can run in the cloud container on a virtual display (`xvfb-run`, then `import -window root shot.png`, or `ffmpeg -f x11grab` for a GIF). A web app: use Playwright. Say in Proof that it was the container, not the user's machine.
- What cannot run in the container: use the user's recording if they give one. Do not ask for one without need.

Never add proof pictures to main or to the PR's branch. Put them on the branch `pr-media`, which is never merged and never deleted:

```bash
git fetch origin pr-media && git worktree add -B pr-media ../pr-media origin/pr-media
# only if the branch does not exist yet: git worktree add --orphan -b pr-media ../pr-media
mkdir -p ../pr-media/pr-<n> && cp shot.png ../pr-media/pr-<n>/
git -C ../pr-media add . && git -C ../pr-media commit -m "Pictures for #<n>" && git -C ../pr-media push origin pr-media
git -C ../pr-media rev-parse HEAD
```
Embed with that commit's sha, so the link keeps working after the merge:
`![what it shows](https://github.com/<owner>/<repo>/blob/<sha>/pr-<n>/shot.png?raw=true)`
In a private repo only people with access see it. Not tried here yet: look at the PR page, or ask the user to, the first time.
