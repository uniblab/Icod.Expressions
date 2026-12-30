# Preserve forward and exact observations independently. A Turkish folded
# search can skip a position that matches when tried exactly.
BEGIN { FS=OFS="\t" }
function flush(   row) {
    if (!length(id)) return
    row=values[2] FS values[3] FS values[5] FS values[6]
    delete values
    if (!(row in flags)) order[++n]=row
    flags[row]=flags[row] flag
    if (flag==7) {
        for (i=1;i<=n;i++) print id "." flags[order[i]],syntax,locale,order[i]
        delete flags
        n=0
    }
}
{
    if (NF!=6 || $1!=$4 || split($1,parts,"/")!=5) exit 2
    if (id!=parts[1] || syntax!=parts[2] || flag!=parts[3]) {
        flush()
        id=parts[1]; syntax=parts[2]; flag=parts[3]
    }
    for (i=2;i<=6;i++) {
        if (i==4) continue
        values[i]=values[i] (values[i] ? "|" : "") $i
    }
}
END { flush() }
