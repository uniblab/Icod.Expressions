BEGIN { FS=OFS="\t"; for(i=1;i<=255;i++) hex[sprintf("%c",i)]=sprintf("%02x",i) }
function encode(s,   result,i) {
    if (s ~ /^hex:([0-9a-f][0-9a-f])+$/) return substr(s,5)
    result=""; for(i=1;i<=length(s);i++) result=result hex[substr(s,i,1)]; return result
}
NR==FNR { profile[++n]=$1; mask[n]=$2; bare[n]=$3; next }
FNR==1 { next }
NF!=4 || seen[$1]++ || $2!~/^[01]$/ { exit 2 }
{
    for(p=1;p<=n;p++) {
        pattern=$3
        if(bare[p]=="false") gsub(/[()]/, "\\\\&", pattern)
        print $1 "/" profile[p],"gnu",mask[p],$2,encode(pattern),encode($4)
    }
}
