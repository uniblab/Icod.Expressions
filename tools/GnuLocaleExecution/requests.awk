# Under LC_ALL=C, encode the complete subject and visit UTF-8 boundaries
# in source order. Leave regex backslashes alone.
BEGIN {
    FS=OFS="\t"
    for (i=1;i<=255;i++) hex[sprintf("%c",i)]=sprintf("%02x",i)
}
function encode(s,   bytes,i) {
    if (s=="<empty>") return ""
    gsub(/<LF>/,"\n",s)
    gsub(/<CR>/,"\r",s)
    gsub(/<TAB>/,"\t",s)
    for (i=1;i<=length(s);i++) {
        if (substr(s,i,5)=="<NUL>") { bytes=bytes "00"; i+=4 }
        else bytes=bytes hex[substr(s,i,1)]
    }
    return bytes
}
NR==FNR { profile[++n]=$1; mask[n]=$2; bare[n]=$3; next }
FNR==1 { next }
NF!=4 || $1!~/^[a-z0-9-]+$/ || seen[$1]++ || $2!~/^[01]$/ || n!=13 { exit 2 }
{
    subject=encode($4)
    for (p=1;p<=n;p++) {
        pattern=$3
        if (bare[p]=="false") gsub(/[()]/, "\\\\&", pattern)
        pattern=encode(pattern)
        for (flags=0;flags<8;flags++) {
            for (start=0;start<=length(subject)/2;start++) {
                if (substr(subject,start*2+1,1) ~ /^[89ab]$/) continue
                for (exact=0;exact<=1;exact++) {
                    print $1 "/" profile[p] "/" flags "/" start "/" exact,mask[p],$2,pattern,subject,start,exact,flags
                }
            }
        }
    }
}
