plugins { id("com.android.application") }

val kitchen = rootProject.projectDir.parentFile
val catalogDir = layout.buildDirectory.dir("generated/kitchen")
val generateCatalog by tasks.registering(Exec::class) {
    val script = rootProject.file("catalog.py")
    inputs.file(script)
    inputs.files(fileTree(kitchen.resolve("data")) {
        include("*.json", "fonts/**", "icons/**", "cookware/starcove-*.webp")
    }, kitchen.resolve("docs/NOTICE.txt"), kitchen.resolve("LICENSE"))
    outputs.dir(catalogDir)
    commandLine(providers.gradleProperty("python").getOrElse("python"),
        "-B", "-X", "utf8", script.absolutePath, catalogDir.get().asFile.absolutePath)
}

android {
    namespace = "io.github.criiispy.petitchef"
    compileSdk = 36
    buildToolsVersion = "36.1.0"
    defaultConfig {
        applicationId = "io.github.criiispy.petitchef"
        minSdk = 28
        targetSdk = 36
        versionCode = 7
        versionName = "0.1.5"
    }
    sourceSets.getByName("main").assets.directories.add(catalogDir.get().asFile.absolutePath)
    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }
    testOptions.unitTests.all {
        it.systemProperty("kitchen.catalog", catalogDir.get().asFile.absolutePath)
        it.systemProperty("kitchen.work", kitchen.resolve(".work").absolutePath)
        it.testLogging.showStandardStreams = true
    }
}
tasks.named("preBuild") { dependsOn(generateCatalog) }
dependencies { testImplementation("junit:junit:4.13.2") }
