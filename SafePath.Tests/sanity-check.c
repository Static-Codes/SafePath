#define _GNU_SOURCE
#include <sys/stat.h>
#include <stddef.h>
#include <stdlib.h>
#include <stdio.h>

// A basic sanity check for SafePath, this should return:
// size=144
// st_dev=0
// st_ino=8
// st_nlink=16
// st_mode=24
// st_uid=28
// st_gid=32
// st_rdev=40
// st_size=48
// st_blksize=56
// st_blocks=64
// st_atim=72
// st_mtim=88
// st_ctim=104
int main()
{
    struct stat st;

    if (sizeof(struct stat) != 144) { 
        // %lu - unsigned long
        // %ld - signed long
        printf(u8"Invalid struct size for stat; expected 144, received {%lu}", sizeof(struct stat)); 
        exit(EXIT_FAILURE); 
    }

    if (offsetof(struct stat, st_dev) != 0) {
        // %lu - unsigned long
        // %ld - signed long
        printf(u8"Invalid offset for st_dev; expected 0, received {%lu}", offsetof(struct stat, st_dev)); 
        exit(EXIT_FAILURE); 
    }

    if (offsetof(struct stat, st_ino) != 8) {
        // %lu - unsigned long
        // %ld - signed long
        printf(u8"Invalid offset for st_ino; expected 8, received {%lu}", offsetof(struct stat, st_ino)); 
        exit(EXIT_FAILURE); 
    }

    if (offsetof(struct stat, st_nlink) != 16) {
        // %lu - unsigned long
        // %ld - signed long
        printf(u8"Invalid offset for st_nlink; expected 16, received {%lu}", offsetof(struct stat, st_nlink)); 
        exit(EXIT_FAILURE); 
    }

    if (offsetof(struct stat, st_mode) != 24) {
        // %lu - unsigned long
        // %ld - signed long
        printf(u8"Invalid offset for st_mode; expected 24, received {%lu}", offsetof(struct stat, st_mode)); 
        exit(EXIT_FAILURE); 
    }

    if (offsetof(struct stat, st_uid) != 28) {
        // %lu - unsigned long
        // %ld - signed long
        printf(u8"Invalid offset for st_uid; expected 28, received {%lu}", offsetof(struct stat, st_uid)); 
        exit(EXIT_FAILURE);
    }

    if (offsetof(struct stat, st_gid) != 32) {
        // %lu - unsigned long
        // %ld - signed long
        printf(u8"Invalid offset for st_gid; expected 32, received {%lu}", offsetof(struct stat, st_gid)); 
        exit(EXIT_FAILURE); 
    }

    if (offsetof(struct stat, st_rdev) != 40) {
        // %lu - unsigned long
        // %ld - signed long
        printf(u8"Invalid offset for st_rdev; expected 40, received {%lu}", offsetof(struct stat, st_rdev)); 
        exit(EXIT_FAILURE);
    }

    if (offsetof(struct stat, st_size) != 48) {
        // %lu - unsigned long
        // %ld - signed long
        printf(u8"Invalid offset for st_size; expected 48, received {%lu}", offsetof(struct stat, st_size)); 
        exit(EXIT_FAILURE);
    }

    if (offsetof(struct stat, st_blksize) != 56) {
        // %lu - unsigned long
        // %ld - signed long
        printf(u8"Invalid offset for st_blksize; expected 56, received {%lu}", offsetof(struct stat, st_blksize)); 
        exit(EXIT_FAILURE);
    }

    if (offsetof(struct stat, st_blocks) != 64) {
        // %lu - unsigned long
        // %ld - signed long
        printf(u8"Invalid offset for st_blocks; expected 64, received {%lu}", offsetof(struct stat, st_blocks)); 
        exit(EXIT_FAILURE);
    }

    if (offsetof(struct stat, st_atim) != 72) {
        // %lu - unsigned long
        // %ld - signed long
        printf(u8"Invalid offset for st_atim; expected 72, received {%lu}", offsetof(struct stat, st_atim)); 
        exit(EXIT_FAILURE);
    }

    if (offsetof(struct stat, st_mtim) != 88) {
        // %lu - unsigned long
        // %ld - signed long
        printf(u8"Invalid offset for st_mtim; expected 88, received {%lu}", offsetof(struct stat, st_mtim)); 
        exit(EXIT_FAILURE);
    }

    if (offsetof(struct stat, st_ctim) != 104) {
        // %lu - unsigned long
        // %ld - signed long
        printf(u8"Invalid offset for st_ctim; expected 104, received {%lu}", offsetof(struct stat, st_ctim)); 
        exit(EXIT_FAILURE);
    }

    
    
    // printf("size=%zu\n", sizeof(struct stat));    
    // printf("st_dev=%zu\n", offsetof(struct stat, st_dev));
    // printf("st_ino=%zu\n", offsetof(struct stat, st_ino));
    // printf("st_nlink=%zu\n", offsetof(struct stat, st_nlink));
    // printf("st_mode=%zu\n", offsetof(struct stat, st_mode));
    // printf("st_uid=%zu\n", offsetof(struct stat, st_uid));
    // printf("st_gid=%zu\n", offsetof(struct stat, st_gid));
    // printf("st_rdev=%zu\n", offsetof(struct stat, st_rdev));
    // printf("st_size=%zu\n", offsetof(struct stat, st_size));
    // printf("st_blksize=%zu\n", offsetof(struct stat, st_blksize));
    // printf("st_blocks=%zu\n", offsetof(struct stat, st_blocks));
    // printf("st_atim=%zu\n", offsetof(struct stat, st_atim));
    // printf("st_mtim=%zu\n", offsetof(struct stat, st_mtim));
    // printf("st_ctim=%zu\n", offsetof(struct stat, st_ctim));
    printf("Passed.\n");
    return 0;
}
