#include <algorithm>
#include <fstream>
#include <iostream>
#include <random>
#include <set>
#include <string>

using namespace std;

namespace {

constexpr int questionCount = 500;
constexpr int categoryCount = 7;
constexpr int difficultyCount = 3;

struct Question {
    const char* category;
    string prompt;
    int answer;
};

int pick(mt19937& rng, int low, int high) {
    return uniform_int_distribution<int>(low, high)(rng);
}

Question algebra(mt19937& rng, int level) {
    const int minimum[] = {1, 6, 13};
    const int maximum[] = {5, 12, 20};
    int a = pick(rng, minimum[level], maximum[level]);
    int x = pick(rng, -20, 20);
    int b = pick(rng, -30, 30);
    return {"Linear Equation", to_string(a) + "x + (" + to_string(b) +
            ") = " + to_string(a * x + b), x};
}

Question arithmetic(mt19937& rng, int level) {
    int a = pick(rng, 2, 20);
    int b = pick(rng, 2, 20);
    int c = pick(rng, 2, 12);
    if (level < 2 && a > b)
        swap(a, b);
    if (level == 0)
        return {"Arithmetic", to_string(a) + " + " + to_string(b) + " = ?", a + b};
    if (level == 1)
        return {"Arithmetic", to_string(a) + " * " + to_string(b) + " = ?", a * b};
    return {"Arithmetic", "(" + to_string(a * b) + " / " + to_string(b) +
            " + " + to_string(c) + ") * " + to_string(b) + " = ?", (a + c) * b};
}

Question geometry(mt19937& rng, int level) {
    int a = pick(rng, 2, 30);
    int b = pick(rng, 2, 30);
    if (level == 0 && a > b)
        swap(a, b);
    if (level == 0)
        return {"Geometry", "Rectangle sides are " + to_string(a) + " and " +
                to_string(b) + ". Find its perimeter.", 2 * (a + b)};
    if (level == 1)
        return {"Geometry", "Triangle base is " + to_string(2 * a) + " and height is " +
                to_string(b) + ". Find its area.", a * b};
    return {"Geometry", "A trapezoid has parallel sides " + to_string(a) + " and " +
            to_string(a + b) + ". Its height is " + to_string(2 * b) +
            ". Find its area.", (2 * a + b) * b};
}

Question probability(mt19937& rng, int level) {
    if (level == 0) {
        int red = pick(rng, 1, 99);
        return {"Probability", "A bag has " + to_string(red) + " red and " +
                to_string(100 - red) + " blue marbles. What percent chance is one draw red?", red};
    }
    int red = pick(rng, 1, 9);
    if (level == 1) {
        int batches = pick(rng, 2, 12);
        return {"Probability", "A bag has " + to_string(red) + " red and " + to_string(10 - red) +
                " blue marbles. In " + to_string(10 * batches) +
                " draws with replacement how many reds are expected?", red * batches};
    }
    int otherRed = pick(rng, red, 9);
    return {"Probability", "Two bags of 10 marbles have " + to_string(red) + " and " +
            to_string(otherRed) + " red marbles respectively. What is the percent chance "
            "of drawing red from both bags in one draw per bag?", red * otherRed};
}

Question statistics(mt19937& rng, int level) {
    int a = pick(rng, 4, 30);
    int b = pick(rng, 1, 10);
    int c = pick(rng, 1, 10);
    if (level == 0)
        return {"Statistics", "Find the range of " + to_string(a + b) + " / " +
                to_string(a) + " / " + to_string(a + b + c) + ".", b + c};
    if (level == 1)
        return {"Statistics", "Find the mean of " + to_string(a + b) + " / " +
                to_string(a - b) + " / " + to_string(a) + ".", a};
    return {"Statistics", "Four values have mean " + to_string(a) + ". Three are " +
            to_string(a - b) + " / " + to_string(a + c) + " / " +
            to_string(a) + ". Find the fourth.", a + b - c};
}

Question numberTheory(mt19937& rng, int level) {
    int a = pick(rng, 2, 30);
    int b = pick(rng, 2, 20);
    int remainder = pick(rng, 0, b - 1);
    if (level == 0)
        return {"Number Theory", "Find the remainder when " + to_string(a * b + remainder) +
                " is divided by " + to_string(b) + ".", remainder};
    // Consecutive multiples share exactly the common scale as their GCD.
    int first = a * b;
    int second = a * (b + 1);
    if (level == 1)
        return {"Number Theory", "Find the GCD of " + to_string(first) + " and " +
                to_string(second) + ".", a};
    return {"Number Theory", "Find the LCM of " + to_string(first) + " and " +
            to_string(second) + ".", first * (b + 1)};
}

Question sequences(mt19937& rng, int level) {
    int first = pick(rng, 2, 20);
    int step = pick(rng, 2, 8);
    if (level == 0)
        return {"Sequences", "Next arithmetic term: " + to_string(first) + " / " +
                to_string(first + step) + " / " + to_string(first + 2 * step) + " / ?",
                first + 3 * step};
    if (level == 1)
        return {"Sequences", "Next geometric term: " + to_string(first) + " / " +
                to_string(first * step) + " / " + to_string(first * step * step) + " / ?",
                first * step * step * step};
    int n = pick(rng, 5, 15);
    return {"Sequences", "Sum the first " + to_string(n) + " arithmetic terms: " +
            to_string(first) + " / " + to_string(first + step) + " / " +
            to_string(first + 2 * step) + " / ...", n * (2 * first + (n - 1) * step) / 2};
}

} // namespace

int main(int argc, char* argv[]) {
    bool mixed = argc == 2 && string(argv[1]) == "--mixed";
    if (argc != 1 && !mixed) {
        cerr << "Usage: " << argv[0] << " [--mixed]\n";
        return 1;
    }

    // Unity's LinearEquations resource accepts only the default bank's equation format.
    const char* outputPath = mixed ? "questions_mixed.csv" : "questions.csv";
    ofstream file(outputPath);
    if (!file) {
        cerr << "Could not open " << outputPath << " for writing.\n";
        return 1;
    }

    file << "ID,Category,Difficulty,Question,CorrectAnswer\n";

    mt19937 rng(random_device{}());
    set<string> used;
    const char* difficulties[] = {"Easy", "Medium", "Hard"};
    using GenerateQuestion = Question (*)(mt19937&, int);
    const GenerateQuestion generators[categoryCount] = {
        algebra, arithmetic, geometry, probability, statistics, numberTheory, sequences
    };

    for (int count = 0; count < questionCount; ++count) {
        int category = mixed ? (count / difficultyCount) % categoryCount : 0;
        int level = count % difficultyCount;
        if (!mixed) {
            int coefficient = pick(rng, 1, 20);
            level = coefficient <= 5 ? 0 : coefficient <= 12 ? 1 : 2;
        }
        Question question = generators[category](rng, level);
        while (!used.insert(question.prompt).second)
            question = generators[category](rng, level);

        // Keep prompts comma-free for readers that split each row on commas.
        file << count + 1 << "," << question.category << "," << difficulties[level]
             << "," << question.prompt << "," << question.answer << "\n";
    }

    file.close();
    if (!file) {
        cerr << "Could not finish writing " << outputPath << ".\n";
        return 1;
    }

    cout << "Successfully generated " << questionCount << " questions in " << outputPath << "!\n";
    return 0;
}

