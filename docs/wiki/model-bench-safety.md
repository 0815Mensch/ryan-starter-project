[Wiki home](../README.md) / Model benchmark safety

# Model benchmark safety

What must be true so that a local model, run on your Windows PC by the [model benchmark](model-bench.md), can do no harm. The gaps come first, the worst at the top. Then each rule with the test that proves it. State: 2 Jan 2027, `main` at `e979d5d`.

How it works: the model works inside a Docker sandbox (`sbx`). Only its own work folder is shared with it. It reaches one thing outside, the runner's proxy on port 11500, which passes its questions on to Ollama.

## Gaps

1. **A model can turn failed hidden tests into a pass.** The runner reads only the exit code of `dotnet test`. Code in the model's work can change that code to "passed" when the tests end. This was tried on ticket `1-1-due-day-fee` with the bug left in: one hidden test failed, and the runner's grader still counted the hidden tests and the check as passed. No test covers it. The judge sees the code, but the pass stands.
2. **A model can stop the whole call.** It has `sudo` in its sandbox, so it can make the sandbox look lost. The runner then stores nothing and stops, and the setups after it do not run. The screen and the finals skip the run after 3 more tries. Read in the code, not tried. The tests cover only a sandbox that is really lost, and expect this stop.
3. **After Ctrl+C, a kill or a crash, things stay running.** The runner does not clean up when it is stopped. A session's sandbox stays until a later call repeats that run. The sandbox of a build stays until you remove it by hand. Programs on the PC may go on too. The model itself gets no more answers, as the proxy ends with the runner. No test.
4. **No test has proven the protections on Windows.** CI runs on Linux, with a stand-in for `sbx`. Most sandbox tests are skipped on Windows (#344 changes that), and no clean run of the tests there is on record. The real `sbx` was only tried by hand: the sandbox on 27 Dec 2026, the wrappers on 29 Dec 2026.
5. **Browser and SSH agent: only the setting is read.** The runner asks `sbx` whether both are off. Nobody has tried from inside a sandbox that they are really closed.
6. **Port 11500 is open to every sandbox on the PC,** also after the benchmark, as the allow rule is for all of them. While a session runs, any program on the PC can use the proxy too. #342 opens the port only for the sandbox of the session.
7. **Memory, processor and disk limits were never seen to hold in the real `sbx`.** The tests only show that the limits are passed on. The disk watch looks at the drive of the temporary folder. If `sbx` keeps its disks on another drive, that one is not watched.
8. **The network check tries few targets:** web pages, one direct address and, for builds, port 11500. It does not try DNS, UDP or other devices in your home network. Rules of `sbx` that share folders are not read. Everything is checked before a run, not during it.
9. **Text in the work can sway the judge.** It can ask for a good score. This cannot be closed fully, as the judge has to read the work. #342 lowers the risk.
10. **A model that does all work in one Claude Code session could invent its reviews.** The runner reads them from output that is written inside the sandbox. Turns and tokens are safe, they come from the proxy.
11. **A weakened check hidden in code can be missed.** The search finds known patterns only.
12. **Some set-up steps are not checked:** that Ollama's cloud is off (`OLLAMA_NO_CLOUD=1`), and that you use a separate Windows user.
13. **The install scripts of the wrappers see the whole repository and port 11500** while the template is made. No model runs then. #342 closes both.

## How to read the tables

Every test below, except those that run only on Windows, was run twice on Linux: as it is, where it passed, and with its rule broken in the code, where it failed (the one for a hanging build never ended). The tests are in `tools/model-bench/ModelBench.Tests`.

| Proven on | Meaning |
|---|---|
| Linux | The test can run on Windows too, but no clean run there is on record. Tests with links need Developer Mode there |
| Linux only | The test is skipped on Windows |
| + PC | Also seen on the PC with the real `sbx`, by hand, on 27 Dec 2026 ([sandbox check](model-bench.md#sandbox-check)) |

No rule is proven by a test on Windows.

## Files of the PC

| Rule | Test | Proven on |
|---|---|---|
| A sandbox gets only the one folder it works in. | `DockerSandboxTests.cs`: `Assert_only_the_given_folder_is_shared_and_skills_and_mcp_are_off` | Linux only, + PC |
| If a file outside that folder can be seen, nothing runs. | `SandboxChecksTests.cs`: `Assert_a_visible_file_outside_loses_the_sandbox` | Linux only |
| A local model always runs in the sandbox, never on the PC itself. | `LocalCommandLineTests.cs`: `Assert_a_local_setup_runs_in_the_sandbox_from_the_command_line` | Linux only |
| Work of a local model is never built on the PC itself. | `SetupTests.cs`: `Assert_builds_on_the_computer_are_refused_with_a_local_role` | Linux |
| Only plain files are taken out of the sandbox, no links and no git settings. | `TakeoverTests.cs`: `Assert_takeover_leaves_links_and_git_settings_behind` | Linux |
| A link in place of the work folder leads the runner to no file of the PC. | `LocalSessionsTests.Links.cs`: `Assert_a_link_in_place_of_the_copy_leads_to_no_file_of_the_computer` | Linux |
| The runner does not write through a link the model left in its home folder. | `HomeFolderTests.cs`: `Assert_settings_are_not_written_through_a_link_in_a_resumed_home` | Linux |
| A file name that Windows reads as another file is left behind. | `TakeoverTests.cs`: `Assert_takeover_leaves_a_name_behind_that_windows_reads_as_another` | Linux only |
| The runner empties only folders it made. | `TemporaryFolderTests.cs`: `Assert_only_folders_of_the_runner_are_emptied` | Linux |
| Emptying a folder never follows a link out of it. | `TemporaryFolderTests.cs`: `Assert_emptying_never_follows_a_link_out` | Linux |
| On Windows, a folder `x.` beside a link `x` does not lead it out either. | `TemporaryFolderTests.cs`: `Assert_a_folder_windows_reads_as_the_link_beside_it_leads_nowhere`, which runs only on Windows and was not run for this page | Not proven |
| The runner runs no git on the history a local model wrote. | `HandoffCopyTests.cs`: `Assert_the_reviewer_gets_a_duplicate_with_history_and_git_runs_in_no_local_copy` | Linux |
| It runs none in a local reviewer's copy of that history either. | `HandoffCopyTests.cs`: `Assert_the_runner_runs_no_git_in_the_local_reviewers_copy_of_a_local_writers_history` | Linux |
| The runner does not read git settings a local model changed. | `HandoffCopyTests.cs`: `Assert_git_settings_a_local_writer_changed_are_not_read` | Linux |
| Git files that start programs or point elsewhere do not reach the reviewer. | `HandoffCopyTests.cs`: `Assert_what_starts_programs_or_names_other_places_stays_out_of_the_reviewers_history` | Linux |
| A Claude reviewer, which runs on the PC, cannot build or run a local model's work. | `LocalWorkReviewTests.cs`: `Assert_a_claude_reviewer_of_local_work_cannot_build` | Linux |
| A file that Claude reads or writes outside its folder is noticed. | `OutsidePathsTests.cs`: `Assert_outside_files_are_found` | Linux |
| Claude's file tools are refused such a file. | `GuardHookTests.cs`: `Assert_the_started_guard_refuses_a_file_outside` | Linux |
| A file name with `@` in the work does not pull that file into a Claude prompt. | `ClaudeCommandTests.cs`: `Assert_a_session_replaces_no_file_mention_with_the_file` | Linux |
| The judge has no tools. | `ClaudeCommandTests.cs`: `Assert_the_judge_gets_no_tools` | Linux |
| Text of a model cannot send control codes to your terminal. | `PrintableTests.cs`: `Assert_the_report_holds_no_control_characters` | Linux |

## Nothing left running or behind

| Rule | Test | Proven on |
|---|---|---|
| Each run gets a new sandbox, which is removed after it. | `DockerSandboxTests.cs`: `Assert_each_run_gets_a_new_sandbox_that_is_removed_after` | Linux only |
| If a sandbox cannot be removed, the call stops. | `DockerSandboxTests.cs`: `Assert_a_sandbox_that_cannot_be_removed_stops_the_call_and_leaves_its_folder_alone` | Linux only |
| The runner touches no work folder whose sandbox is still there. | `LocalSessionsTests.Links.cs`: `Assert_nothing_is_touched_in_a_work_folder_whose_sandbox_is_still_there` | Linux |
| A session's sandbox left by a killed call is removed when the run is repeated. | `RepeatedRunsTests.Sandbox.cs`: `Assert_a_sandbox_a_killed_call_left_is_removed_before_its_folder_is_emptied` | Linux only |
| A build's sandbox left by a killed call is removed. | No test: the runner does not do it (gap 3) | Not proven |
| Programs left in the background on the PC are stopped. | `ProcessRunnerTests.cs`: `Assert_a_program_left_in_the_background_is_stopped`. Windows has other code and a test of its own, `Assert_windows_stops_a_program_whose_parent_has_ended`, which was not run for this page. On Windows, the runner misses a program started in the first instant of a run or through a Windows service | Linux only |
| The proxy closes when the session ends. | `RunRecordsTests.cs`: `Assert_a_request_still_open_when_the_session_ends_is_logged` | Linux |
| The network rules for making the template are removed before it is saved. | `TemplateTests.cs`: `Assert_the_template_script_saves_a_template_without_its_rules` | Linux only, + PC |

## Network, credentials, browser and SSH agent

| Rule | Test | Proven on |
|---|---|---|
| If a web page or a direct address answers, nothing runs. | `SandboxChecksTests.cs`: `Assert_a_working_web_request_loses_the_sandbox` | Linux only. PC: both were closed |
| The only allow rule is the one for port 11500. | `SandboxChecksTests.cs`: `Assert_another_or_no_allow_rule_loses_the_sandbox` | Linux only |
| A rule the runner does not understand stops the run. | `SandboxChecksTests.cs`: `Assert_an_allow_rule_that_is_not_understood_loses_the_sandbox` | Linux only |
| A build cannot reach the proxy either. | `SandboxBuildHostTests.cs`: `Assert_a_build_shares_only_its_folder_and_has_the_proxy_port_denied` | Linux, + PC |
| If a build can reach the proxy all the same, nothing is built. | `SandboxChecksTests.cs`: `Assert_an_open_proxy_port_loses_a_build_sandbox` | Linux only |
| No sandbox is made while the browser or SSH agent setting is on. | `DockerSandboxTests.cs`: `Assert_an_open_setting_is_named_and_no_sandbox_is_made` | Linux only (gap 5) |
| No token of yours is given to `sbx`. | `DockerSandboxTests.cs`: `Assert_no_token_of_the_user_reaches_sbx` | Linux only |
| The sandbox gets only variables the runner sets, with Claude Code. | `ClaudeCodeLaunchTests.cs`: `Assert_only_variables_of_the_runner_reach_the_sandbox` | Linux |
| The same holds for the other wrappers. | `HomeFolderLaunchTests.cs`: `Assert_only_variables_of_the_runner_and_the_wrapper_reach_the_sandbox` | Linux |
| The proxy passes on only the two calls that ask a model. | `ModelProxyRequestTests.cs`: `Assert_only_the_two_model_calls_are_forwarded` | Linux |
| The proxy always asks the model of the setup, no other. | `ModelProxyRequestTests.cs`: `Assert_the_setups_model_is_written_into_every_request` | Linux |
| Unknown fields of a request are dropped. | `ModelProxyFilterTests.cs`: `Assert_a_field_name_in_another_case_is_not_forwarded` | Linux |
| Tools that Ollama would run itself, such as a web search, are dropped. | `ModelProxyFilterTests.cs`: `Assert_a_tool_the_server_would_run_is_not_forwarded` | Linux |
| A web page in your browser cannot use the proxy. | `ModelProxyFilterTests.cs`: `Assert_a_request_of_a_web_page_is_refused` | Linux |
| The proxy listens only on the PC itself, not in your home network. | No test: the code does it, but no test tries another address | Not proven |

## Hidden tests, grading and counting

| Rule | Test | Proven on |
|---|---|---|
| The model's folder holds no hidden tests and no reference solution. | `WorkspaceTests.cs`: `Assert_the_copy_has_no_ticket_hidden_tests_or_reference` | Linux |
| The model cannot change whether hidden tests passed. | No test: it can (gap 1) | Not true |
| Changed build rules are put back before grading, and added ones are removed. | `GraderTests.cs`: `Assert_changed_rule_files_are_restored_and_added_ones_removed` | Linux |
| Programs the model built before are not used for grading. | `GraderTests.cs`: `Assert_old_bin_and_obj_of_the_model_are_not_used` | Linux |
| Code that runs during the hidden tests cannot change what the check sees. | `GradingCopyTests.cs`: `Assert_code_run_by_the_hidden_tests_cannot_change_what_is_checked` | Linux |
| A weakened check that is found fails the run. | `GraderFailureTests.cs`: `Assert_a_found_weakening_fails_the_check` | Linux |
| Work that kills its own build every time fails, and the others go on. | `GraderTroubleTests.cs`: `Assert_work_that_kills_its_builds_every_time_has_failed` | Linux |
| A model cannot stop the call by making its sandbox look lost. | No test: it can (gap 2) | Not true |
| Instruction files the model wrote do not reach the reviewer. | `TakeoverTests.cs`: `Assert_takeover_removes_every_wrappers_instruction_and_settings_files` | Linux |
| Instruction files that `sbx` puts above the work folder are removed. | `SandboxChecksTests.cs`: `Assert_instruction_files_above_the_shared_folder_are_removed` | Linux only |
| Turns and tokens are counted by the proxy, not by the model's side. | `LocalSessionsTests.cs`: `Assert_turns_and_tokens_come_from_the_proxy_and_not_from_the_wrapper` | Linux |
| A line of a change cannot pose as the start of another change. | `CodeChangeTests.cs`: `Assert_a_line_break_inside_a_line_hides_nothing_and_forges_no_heading` | Linux |
| A line of a whole file cannot do so either, as each is indented. | `JudgeTests.Files.cs`: `Assert_the_judge_gets_each_touched_file_as_it_is_after_the_change` | Linux |
| A huge change does not keep the others from being judged. | `JudgeTests.Groups.cs`: `Assert_large_changes_share_a_group_only_up_to_the_size_limit` | Linux |
| A prompt too long for any judge is not sent. | `JudgeTests.Groups.cs`: `Assert_a_prompt_no_model_can_read_is_not_sent` | Linux |
| A change that cannot be applied is named, and the others are scored. | `JudgeTests.Files.cs`: `Assert_a_change_that_does_not_apply_is_named_and_the_others_are_scored` | Linux |

## Memory, disk and time

| Rule | Test | Proven on |
|---|---|---|
| A sandbox is started with a limit for memory and processors. | `DockerSandboxTests.cs`: `Assert_only_the_given_folder_is_shared_and_skills_and_mcp_are_off` | Linux only (gap 7) |
| It gets a quarter of the memory, at least 4 and at most 8 GiB. | `SandboxSizeTests.cs`: `Assert_a_sandbox_gets_a_quarter_of_the_memory_from_4_to_8_gibibytes` | Linux |
| A session that passes its time limit is ended and its sandbox removed. | `DockerSandboxTests.cs`: `Assert_a_sandbox_is_removed_after_a_time_limit` | Linux only |
| A build that hangs is ended at its time limit. | `GraderStopTests.cs`: `Assert_a_hanging_test_ends_as_timed_out` | Linux |
| A session that goes on past its turns is stopped. | `LocalSessionsTests.Stops.cs`: `Assert_a_wrapper_that_goes_on_past_the_turn_cap_is_stopped` | Linux |
| So is one that goes on past the model's context size. | `LocalSessionsTests.Stops.cs`: `Assert_a_wrapper_that_goes_on_past_the_context_limit_is_stopped` | Linux |
| A session starts only with 4 GiB free on the drive. | `DiskFloorRunTests.cs`: `Assert_a_session_starts_only_with_twice_the_floor_free` | Linux |
| A program is stopped when less than 2 GiB are left. | `ProcessRunnerTests.cs`: `Assert_a_running_program_that_fills_the_drive_is_stopped` | Linux only |
| A program that prints without end is stopped. | `ProcessRunnerTests.cs`: `Assert_a_program_printing_past_the_output_cap_is_stopped` | Linux only |
| Work above 128 MiB or 20,000 files and folders fails and is not read. | `LocalSessionsTests.Size.cs`: `Assert_work_above_the_size_limit_is_stored_as_failed_and_not_read` | Linux |
| A request above 8 MiB is not passed on and ends the session. | `ModelProxyLimitTests.cs`: `Assert_a_request_above_the_limit_is_not_passed_on_and_ends_the_session` | Linux |
| An answer above 64 MiB is cut off. | `ModelProxyErrorLimitTests.cs`: `Assert_an_answer_past_the_answer_cap_is_broken_off_and_counts_as_an_error` | Linux |
| The proxy takes at most 128 connections. | `ModelProxyLimitTests.cs`: `Assert_a_connection_above_the_limit_is_closed` | Linux |
| After too many errors in a row, the proxy refuses the next request. | `ModelProxyErrorLimitTests.cs`: `Assert_the_request_after_too_many_errors_in_a_row_is_refused` | Linux |

[Back to wiki home](../README.md)
