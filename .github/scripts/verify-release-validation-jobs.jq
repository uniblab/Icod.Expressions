[
  "metadata", "Linux x64", "Linux ARM64", "Windows x64", "Windows ARM64",
  "macOS x64", "macOS ARM64", "package"
] as $required
| ["publish-nuget", "publish-github-packages", "github-release"] as $unpublished
| (.total_count == (($required | length) + ($unpublished | length)))
  and (([.jobs[].name] | sort) == (($required + $unpublished) | sort))
  and all(.jobs[]; .status == "completed"
    and (if (.name as $name | $required | index($name)) != null
      then .conclusion == "success" else .conclusion == "skipped" end))
