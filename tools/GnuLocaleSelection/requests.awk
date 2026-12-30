# LC_ALL=C gives byte coordinates. The two alphabet fields each hold a
# complete scalar, so each recursively added offset is a UTF-8 boundary.
BEGIN { FS=OFS="\t" }
function emit(id,fold,source,subject,start,exact,   p,pattern) {
    for (p=1;p<=n;p++) {
        pattern=source
        if (parens[p]=="false") gsub(/[()]/, "\\\\&", pattern)
        if (braces[p]=="false") gsub(/[{}]/, "\\\\&", pattern)
        if (bars[p]=="false") gsub(/[|]/, "\\\\&", pattern)
        print id "/" start "/" exact "/" profile[p],mask[p],fold,pattern,subject,start,exact
    }
}
function expand(s,depth,limit,   i) {
    if (depth==limit) {
        for (i=0;i<=depth;i++) {
            emit($1 "." s,0,$2,s,offset[i],0)
            emit($1 "." s,0,$2,s,offset[i],1)
        }
        return
    }
    offset[depth+1]=length(s $3)
    expand(s $3,depth+1,limit)
    offset[depth+1]=length(s $4)
    expand(s $4,depth+1,limit)
}
NR==FNR { profile[++n]=$1; mask[n]=$2; parens[n]=$3; braces[n]=$4; bars[n]=$5; next }
FNR==1 { next }
$1!~/^[a-z0-9-]+$/ || seen[$1]++ || n!=13 { exit 2 }
FILENAME==ARGV[2] {
    if (NF!=6 || $2!~/^[01]$/ || $5!~/^[0-9]+$/ || $6!~/^[01]$/) exit 2
    emit($1,$2,$3,$4,$5,$6)
    next
}
{
    if (NF!=4 || !length($3) || !length($4) || $3==$4) exit 2
    offset[0]=0
    for (size=0;size<=4;size++) expand("",0,size)
}
