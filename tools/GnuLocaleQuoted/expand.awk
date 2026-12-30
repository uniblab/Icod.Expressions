# Emit directed cases in the locale selection runner's format. Split only
# on explicit delimiters so each non-ASCII scalar keeps its UTF-8 bytes.
BEGIN { FS=OFS="\t"; print "id","fold","pattern","subject","startByte","exact" }
NR==1 { next }
NF!=2 || $1!~/^[a-z]+$/ || seen[$1]++ { exit 2 }
{
    n=split($2,letters,/[|]/)
    count=n
    if ($1 ~ /^(b|s|w)$/) {
        letters[++count]="_"
        letters[++count]="!"
        letters[++count]=" "
    }
    for (i=1;i<=n;i++) {
        if (!length(letters[i]) || used[letters[i]]++) exit 2
        for (j=1;j<=count;j++) {
            for (quote=0;quote<=1;quote++) {
                for (fold=0;fold<=1;fold++) {
                    id=$1 "-" i "-" j "-" quote "-" fold
                    print id,fold,"^(" (quote ? "\\" : "") letters[i] ")$",letters[j],0,1
                }
            }
        }
    }
}
