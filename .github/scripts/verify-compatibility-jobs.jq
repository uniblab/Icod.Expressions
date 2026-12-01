[
  "Compatibility Linux x64", "Compatibility Windows x64", "Compatibility macOS x64"
] as $expected
| (.total_count == ($expected | length))
  and (([.jobs[].name] | sort) == ($expected | sort))
  and all(.jobs[]; .status == "completed" and .conclusion == "success")
