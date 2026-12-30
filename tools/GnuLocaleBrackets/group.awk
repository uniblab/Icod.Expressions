BEGIN { FS=OFS="\t"; print "id","profiles",columns }
{
    split($1, parts, "/"); id=parts[1]; profile=parts[2]
    row=substr($0, length($1)+2)
    key=id SUBSEP row
    if(!(key in names)) { order[++n]=key; ids[key]=id; values[key]=row }
    names[key]=names[key] (names[key] ? "," : "") profile
    counts[key]++
}
END { for(i=1;i<=n;i++) { k=order[i]; print ids[k],(counts[k]==13 ? "*" : names[k]),values[k] } }
