[.workflow_runs[]
  | select(.head_sha == $sha and .head_branch == "main" and .event == "push"
    and .status == "completed" and .conclusion == "success")]
| first | .id // empty
