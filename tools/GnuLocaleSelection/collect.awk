# Preserve all four native columns. For the 19 unanchored families, retain
# one forward row per subject and verify every other observation against it.
BEGIN { FS=OFS="\t" }
function translate(r,offset,exact,   count,groups,i,bounds,result) {
    if (r=="N" || r=="E:REG_ECOLLATE") return r
    if (r !~ /^M:/) exit 2
    count=split(substr(r,3),groups,";")
    result="M:"
    for (i=1;i<=count;i++) {
        if (split(groups[i],bounds,",")!=2) exit 2
        if (i==1 && exact && bounds[1]!=0) return "N"
        if (i>1) result=result ";"
        if (groups[i]=="-1,-1") result=result groups[i]
        else {
            if (bounds[1]<0 || bounds[2]<bounds[1]) exit 2
            result=result (bounds[1]+offset) "," (bounds[2]+offset)
        }
    }
    return result
}
{
    if (NF!=6 || $1!=$4 || split($1,parts,"/")!=4) exit 2
    id=parts[1]; start=parts[2]; exact=parts[3]; syntax=parts[4]
    period=index(id,".")
    if (period) {
        suffix=substr(id,1,period) substr(id,period+1+start)
        for (i=2;i<=6;i++) {
            if (i==4) continue
            if (!start && !exact) base[id,syntax,i]=$i
            if (translate(base[suffix,syntax,i],start,exact)!=$i) {
                print "Cannot reproduce native result",$1,i,$i > "/dev/stderr"
                exit 2
            }
        }
        if (start || exact) next
    }
    print id,syntax,locale,$2,$3,$5,$6
}
