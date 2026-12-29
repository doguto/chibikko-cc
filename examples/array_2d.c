int main()
{
    int m[2][3];
    int i;
    int j;
    for (i = 0; i < 2; i = i + 1)
    {
        for (j = 0; j < 3; j = j + 1)
        {
            m[i][j] = i * 10 + j;
        }
    }
    return m[1][2] + m[0][1];
}
