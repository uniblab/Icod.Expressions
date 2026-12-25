[
  "Linux x64", "Linux ARM64", "Windows x64", "Windows ARM64",
  "macOS x64", "macOS ARM64", "Pinned Gnulib oracle"
] as $expected
| (.total_count == ($expected | length))
  and (([.jobs[].name] | sort) == ($expected | sort))
  and all(.jobs[]; .status == "completed" and .conclusion == "success")
