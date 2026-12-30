# Combine identical outcome rows first across locales, then across syntax masks.
BEGIN { FS=OFS="\t"; print "id","profiles","locales","glibc","glibcNoSub","included","includedNoSub" }
NR==FNR { names[++size]=$1; next }
function masks(key,   i,except) {
    if (totals[key]==size) return "*"
    if (totals[key]<=size/2) return profiles[key]
    for (i=1;i<=size;i++) {
        if (!index("," profiles[key] ",", "," names[i] ",")) except=except (except ? "," : "!") names[i]
    }
    return except
}
{
    values=$4 FS $5 FS $6 FS $7
    key=$1 SUBSEP $2 SUBSEP values
    if (!(key in cities)) { order[++n]=key; id[key]=$1; syntax[key]=$2; row[key]=values }
    cities[key]=cities[key] (cities[key] ? "," : "") $3
    count[key]++
}
END {
    for (i=1;i<=n;i++) {
        k=order[i]
        locales=count[k]==4 ? "*" : cities[k]
        values=locales FS row[k]
        key=id[k] SUBSEP values
        if (!(key in profiles)) { keys[++m]=key; ids[key]=id[k]; rows[key]=values }
        profiles[key]=profiles[key] (profiles[key] ? "," : "") syntax[k]
        totals[key]++
    }
    for (i=1;i<=m;i++) {
        k=keys[i]
        print ids[k],masks(k),rows[k]
    }
}
